using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

// One running reader per user. A second start hands its file to the first and exits.
static class Instance
{
    static Mutex mutex;
    static string Name { get { return "PdfReader." + Environment.UserName + "." + System.Diagnostics.Process.GetCurrentProcess().SessionId; } }

    public static bool IsFirst()
    {
        bool created;
        mutex = new Mutex(true, "Local\\" + Name, out created);
        return created;
    }

    public static void Send(string file)
    {
        try
        {
            using (var pipe = new NamedPipeClientStream(".", Name, PipeDirection.Out))
            {
                pipe.Connect(3000);
                var bytes = Encoding.UTF8.GetBytes(file);
                pipe.Write(bytes, 0, bytes.Length);
            }
        }
        catch (TimeoutException) { }
        catch (IOException) { }
    }

    public static void Listen(Action<string> received)
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using (var pipe = new NamedPipeServerStream(Name, PipeDirection.In))
                    {
                        pipe.WaitForConnection();
                        using (var reader = new StreamReader(pipe, Encoding.UTF8)) received(reader.ReadToEnd());
                    }
                }
                catch (IOException) { Thread.Sleep(500); }
                catch (UnauthorizedAccessException) { Thread.Sleep(2000); } // the name is held by another account
                catch (InvalidOperationException) { return; } // the window is gone
            }
        });
        thread.IsBackground = true;
        thread.Start();
    }
}
