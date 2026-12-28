using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

// One page that is nothing but a picture. Size is in points (1/72 inch).
public class ImagePage
{
    public byte[] Jpeg;
    public double Width, Height;          // of the page
    public double X, Y, ImageW, ImageH;   // where the picture sits, from the bottom-left
}

// Builds new PDFs out of pictures: photos, stamped copies and shrunken copies.
public static class ImagePdf
{
    public static byte[] Jpeg(Bitmap image, int quality)
    {
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using (var memory = new MemoryStream())
        using (var settings = new EncoderParameters(1))
        {
            settings.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
            image.Save(memory, codec, settings);
            return memory.ToArray();
        }
    }

    // A page of an open document as a picture at the given resolution.
    public static Bitmap Render(IntPtr doc, int index, double dpi)
    {
        double pw, ph;
        Native.FPDF_GetPageSizeByIndex(doc, index, out pw, out ph);
        double scale = Math.Min(dpi / 72, 6000 / Math.Max(pw, ph)); // very large sheets stay within memory
        int w = Math.Max(1, (int)(pw * scale)), h = Math.Max(1, (int)(ph * scale));
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        IntPtr target = Native.FPDFBitmap_CreateEx(w, h, 4, data.Scan0, data.Stride);
        Native.FPDFBitmap_FillRect(target, 0, 0, w, h, 0xFFFFFFFF);
        IntPtr page = Pdf.Shown(doc, index);
        if (page == IntPtr.Zero)
        {
            Native.FPDFBitmap_Destroy(target);
            bitmap.UnlockBits(data);
            bitmap.Dispose();
            throw new IOException(L.T("อ่านหน้า ", "Cannot read page ") + (index + 1) + L.T(" ไม่ได้", ""));
        }
        Native.FPDF_RenderPageBitmap(target, page, 0, 0, w, h, 0, 0x800 | 1);
        Native.FPDF_ClosePage(page);
        Native.FPDFBitmap_Destroy(target);
        bitmap.UnlockBits(data);
        return bitmap;
    }

    public static void Save(IList<ImagePage> pages, string output)
    {
        if (pages.Count == 0) throw new ArgumentException(L.T("ไม่มีหน้าให้บันทึก", "There are no pages to save"));
        Pdf.Init();
        Pdf.RefuseExisting(output);
        IntPtr doc = Native.FPDF_CreateNewDocument();
        try
        {
            for (int i = 0; i < pages.Count; i++) Add(doc, i, pages[i]);
            Pdf.Save(doc, output);
        }
        finally { Native.FPDF_CloseDocument(doc); }
    }

    static void Add(IntPtr doc, int index, ImagePage source)
    {
        IntPtr page = Native.FPDFPage_New(doc, index, source.Width, source.Height);
        IntPtr image = Native.FPDFPageObj_NewImageObj(doc);
        var bytes = source.Jpeg;
        Native.GetBlock read = (param, position, buffer, size) =>
        {
            if ((long)position + size > bytes.Length) return 0;
            Marshal.Copy(bytes, (int)position, buffer, (int)size);
            return 1;
        };
        var file = new Native.FileAccess_ { Length = (uint)bytes.Length, Read = Marshal.GetFunctionPointerForDelegate(read) };
        int loaded = Native.FPDFImageObj_LoadJpegFileInline(IntPtr.Zero, 0, image, ref file);
        GC.KeepAlive(read);
        if (loaded == 0) throw new IOException(L.T("ใส่ภาพลง PDF ไม่ได้", "Cannot put the picture into the PDF"));
        Native.FPDFImageObj_SetMatrix(image, source.ImageW, 0, 0, source.ImageH, source.X, source.Y);
        Native.FPDFPage_InsertObject(page, image);
        Native.FPDFPage_GenerateContent(page);
        Native.FPDF_ClosePage(page);
    }

    // A picture that covers a page of the same shape.
    public static ImagePage Full(byte[] jpeg, double width, double height)
    {
        return new ImagePage { Jpeg = jpeg, Width = width, Height = height, ImageW = width, ImageH = height };
    }

    // ---- photos to PDF ----

    // Each photo becomes one A4 page, turned the way the camera held it.
    public static void FromPhotos(IList<string> files, string output)
    {
        var pages = new List<ImagePage>();
        foreach (string file in files)
        {
            using (var loaded = new Bitmap(file))
            {
                bool frames = loaded.FrameDimensionsList.Contains(FrameDimension.Page.Guid);
                for (int i = 0, n = frames ? loaded.GetFrameCount(FrameDimension.Page) : 1; i < n; i++)
                {
                    if (frames) loaded.SelectActiveFrame(FrameDimension.Page, i);
                    pages.Add(Photo(loaded));
                }
            }
        }
        Save(pages, output);
    }

    static ImagePage Photo(Bitmap loaded)
    {
        Upright(loaded);
        double shrink = Math.Min(1.0, 2480.0 / Math.Max(loaded.Width, loaded.Height)); // about 300 dpi on A4
        int w = Math.Max(1, (int)(loaded.Width * shrink)), h = Math.Max(1, (int)(loaded.Height * shrink));
        using (var flat = new Bitmap(w, h, PixelFormat.Format24bppRgb))
        {
            using (var g = Graphics.FromImage(flat))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(loaded, 0, 0, w, h);
            }
            bool wide = w > h;
            double pw = wide ? 842 : 595, ph = wide ? 595 : 842, margin = 18;
            double fit = Math.Min((pw - 2 * margin) / w, (ph - 2 * margin) / h);
            return new ImagePage { Jpeg = Jpeg(flat, 85), Width = pw, Height = ph, ImageW = w * fit, ImageH = h * fit, X = (pw - w * fit) / 2, Y = (ph - h * fit) / 2 };
        }
    }

    static void Upright(Bitmap image)
    {
        const int Orientation = 0x112;
        if (!image.PropertyIdList.Contains(Orientation)) return;
        int value = image.GetPropertyItem(Orientation).Value[0];
        RotateFlipType[] turns = { RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone,
            RotateFlipType.Rotate180FlipX, RotateFlipType.Rotate90FlipX, RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone };
        if (value > 1 && value < turns.Length) image.RotateFlip(turns[value]);
    }

    // ---- shrink to a size limit ----

    static readonly int[][] Steps = { new[] { 150, 75 }, new[] { 130, 65 }, new[] { 110, 58 }, new[] { 96, 50 }, new[] { 80, 45 }, new[] { 65, 38 } };

    // Writes a copy no bigger than 'limit' bytes, at the best quality that fits. Its text becomes picture.
    // Returns the size written, or 0 when even the smallest setting is too big (nothing is written).
    public static long Shrink(IntPtr doc, string output, long limit, Action<string> progress = null)
    {
        int count = Native.FPDF_GetPageCount(doc);
        foreach (var step in Steps)
        {
            var pages = new List<ImagePage>();
            long total = 1024;
            for (int i = 0; i < count && total <= limit; i++)
            {
                if (progress != null) progress(L.T("หน้า ", "Page ") + (i + 1) + "/" + count + L.T(" ความละเอียด ", " at ") + step[0]);
                double w, h;
                Native.FPDF_GetPageSizeByIndex(doc, i, out w, out h);
                using (var image = Render(doc, i, step[0]))
                {
                    var jpeg = Jpeg(image, step[1]);
                    pages.Add(Full(jpeg, w, h));
                    total += jpeg.Length + 600; // plus the page's own bookkeeping
                }
            }
            if (total > limit) continue;
            Save(pages, output);
            long written = new FileInfo(output).Length;
            if (written <= limit) return written;
            File.Delete(output); // the estimate was a little short: try the next step down
        }
        return 0;
    }
}
