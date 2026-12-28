using System;
using System.Drawing;
using System.Windows.Forms;

// A small window for long jobs. The job reports each step, which keeps the window alive and
// lets the person stop it. Returns false when stopped; nothing has been saved then.
public class Progress : DarkForm
{
    readonly Label step = new Label { AutoSize = true };
    bool stop, done;
    Exception failed;

    Progress(string title, Action<Action<string>> job) : base(title, 320, 104)
    {
        step.Location = new Point(Theme.S(16), Theme.S(18));
        var cancel = new FlatButton("", L.T("หยุด", "Stop")) { Outline = true };
        cancel.Location = new Point(Theme.S(304) - cancel.Width, Theme.S(56));
        cancel.Click += (s, e) => stop = true;
        Controls.Add(step);
        Controls.Add(cancel);
        Shown += (s, e) => BeginInvoke((Action)(() =>
        {
            try
            {
                job(message =>
                {
                    step.Text = message;
                    Application.DoEvents();
                    if (stop) throw new OperationCanceledException();
                });
            }
            catch (OperationCanceledException) { stop = true; }
            catch (Exception error) { failed = error; }
            done = true;
            Close();
        }));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!done) { stop = true; e.Cancel = true; }
        base.OnFormClosing(e);
    }

    public static bool Run(IWin32Window owner, string title, Action<Action<string>> job)
    {
        using (var form = new Progress(title, job))
        {
            form.ShowDialog(owner);
            if (form.failed != null) throw new System.IO.IOException(form.failed.Message, form.failed);
            return !form.stop;
        }
    }
}
