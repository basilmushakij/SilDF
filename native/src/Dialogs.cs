using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

public class DarkForm : Form
{
    public DarkForm(string title, int width, int height)
    {
        Text = title;
        Font = Theme.Ui;
        BackColor = Theme.Bar;
        ForeColor = Theme.Text;
        ClientSize = new Size(Theme.S(width), Theme.S(height));
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
        KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitleBar(Handle);
    }
}

static class Prompt
{
    // Returns null when cancelled.
    public static string Ask(IWin32Window owner, string title, string message, bool secret)
    {
        using (var form = new DarkForm(title, 400, 140))
        {
            var label = new Label { Text = message, AutoSize = true, Location = new Point(Theme.S(16), Theme.S(16)) };
            var field = new Field(Theme.S(368), "") { Location = new Point(Theme.S(16), Theme.S(46)) };
            field.Box.UseSystemPasswordChar = secret;
            var ok = new FlatButton("", L.T("ตกลง", "OK"), true) { Location = new Point(Theme.S(312), Theme.S(94)), Width = Theme.S(72) };
            ok.Click += (s, e) => form.DialogResult = DialogResult.OK;
            field.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                form.DialogResult = DialogResult.OK;
            };
            form.Controls.AddRange(new Control[] { label, field, ok });
            form.Shown += (s, e) => field.Box.Focus();
            return form.ShowDialog(owner) == DialogResult.OK ? field.Box.Text : null;
        }
    }
}

