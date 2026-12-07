using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WindowSweaters
{
    internal static class VerificationRunner
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 0 || (args[0] != "--verify" && args[0] != "--test-window")) return Program.Main(args);
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args[0] == "--test-window")
            {
                using (Form form = new VerificationTarget { Text = "Window Sweaters verification target", StartPosition = FormStartPosition.Manual, Location = new Point(140, 140), Size = new Size(540, 340) })
                {
                    uint parent;
                    if (args.Length > 1 && UInt32.TryParse(args[1], out parent))
                        form.Activated += delegate { Native.AllowSetForegroundWindow(parent); };
                    form.Controls.Add(new Label { Text = "Window Sweaters\n\nTemporary verification window", AutoSize = true, Location = new Point(35, 45), Font = new Font("Microsoft YaHei UI", 12) });
                    Application.Run(form);
                }
                return 0;
            }
            if (args.Length < 3 || !File.Exists(args[2])) return 2;
            Verification.ProductExecutablePath = Path.GetFullPath(args[2]);
            return Verification.Run(args[1]);
        }
    }
}
