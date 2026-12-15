using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

// The app's dialogs: plain Windows Forms with the dialog role, so screen readers read their text when they open. The
// first button is the default (Enter) and has the focus; the last one is what Escape chooses.
namespace HearthstoneAccessApp
{
    internal static class Ui
    {
        internal const string Title = "Hearthstone Access";

        private static Form NewForm(string title)
        {
            return new Form
            {
                Text = title,
                AccessibleName = title,
                AccessibleRole = AccessibleRole.Dialog,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = SystemFonts.MessageBoxFont,
                TopMost = true,
            };
        }

        private static FlowLayoutPanel Column() =>
            new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(12), WrapContents = false };

        private static Label Text(string text, int width = 560) =>
            new Label { Text = text, AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(4, 4, 4, 12) };

        // A row of buttons; clicking one sets the answer and closes the form
        private static FlowLayoutPanel Buttons(Form form, string[] buttons, Action<string> chosen, out Button first, out Button last)
        {
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = buttons.Length > 3 };
            first = null;
            last = null;
            foreach (var caption in buttons)
            {
                var button = new Button { Text = caption, AutoSize = true, Margin = new Padding(4), MinimumSize = new Size(90, 0) };
                var answer = caption;
                button.Click += (s, e) => { chosen(answer); form.Close(); };
                row.Controls.Add(button);
                first = first ?? button;
                last = button;
            }
            return row;
        }

        internal static void Message(string text) => Ask(text, "OK");

        // The chosen button's text, or null if the window was closed
        internal static string Ask(string text, params string[] buttons)
        {
            string chosen = null;
            using (var form = NewForm(Title))
            {
                var layout = Column();
                layout.Controls.Add(Text(text));
                layout.Controls.Add(Buttons(form, buttons, a => chosen = a, out var first, out var last));
                form.Controls.Add(layout);
                form.AcceptButton = first;
                form.CancelButton = last;
                form.Shown += (s, e) => { form.Activate(); first?.Focus(); };
                form.ShowDialog();
            }
            AppLog.Write($"asked: {FirstLine(text)} -> {chosen ?? "(closed)"}");
            return chosen;
        }

        // A text box to type in, with the question above it: (button, text), or null if cancelled (the last button)
        internal static Tuple<string, string> AskText(string text, string answer, params string[] buttons)
        {
            string chosen = null;
            string typed = answer ?? "";
            using (var form = NewForm(Title))
            {
                var layout = Column();
                var label = Text(text);
                layout.Controls.Add(label);
                var box = new TextBox { Text = answer ?? "", Width = 560, Margin = new Padding(4, 0, 4, 12), AccessibleName = FirstLine(text) };
                layout.Controls.Add(box);
                layout.Controls.Add(Buttons(form, buttons, a => { chosen = a; typed = box.Text; }, out var first, out var last));
                form.Controls.Add(layout);
                form.AcceptButton = first;
                form.CancelButton = last;
                form.Shown += (s, e) => { form.Activate(); box.Focus(); box.SelectAll(); };
                form.ShowDialog();
            }
            if (chosen == null || chosen == buttons[buttons.Length - 1] && buttons.Length > 1)
            {
                return null;
            }
            return Tuple.Create(chosen, typed);
        }

        // A list to choose from: the chosen item, or null for the cancel button (or Escape)
        internal static string Choose(string[] items, string prompt, string ok, string cancel, int selected = 0)
        {
            string chosen = null;
            using (var form = NewForm(Title))
            {
                var layout = Column();
                layout.Controls.Add(Text(prompt));
                var list = new ListBox { Width = 560, Height = Math.Min(20, Math.Max(4, items.Length)) * 18 + 8, Margin = new Padding(4, 0, 4, 12), AccessibleName = FirstLine(prompt), IntegralHeight = false };
                list.Items.AddRange(items);
                if (items.Length > 0)
                {
                    list.SelectedIndex = Math.Max(0, Math.Min(selected, items.Length - 1));
                }
                layout.Controls.Add(list);
                layout.Controls.Add(Buttons(form, new[] { ok, cancel }, a => { if (a == ok && list.SelectedIndex >= 0) chosen = items[list.SelectedIndex]; }, out var first, out var last));
                list.DoubleClick += (s, e) => first.PerformClick();
                form.Controls.Add(layout);
                form.AcceptButton = first;
                form.CancelButton = last;
                form.Shown += (s, e) => { form.Activate(); list.Focus(); };
                form.ShowDialog();
            }
            return chosen;
        }

        private static string FirstLine(string text)
        {
            var line = (text ?? "").Split('\n')[0].Trim();
            return line.Length > 120 ? line.Substring(0, 117) + "..." : line;
        }

        // Runs work while a small window says what's happening
        // The window closes when the work is done: a timer on the window's own thread checks every fifth of a second
        // (before, a callback from the work closed it, and a window that missed it stayed open for good)
        internal static T Wait<T>(string what, Func<T> work)
        {
            T result = default(T);
            Exception failure = null;
            AppLog.Write("start: " + what);
            var started = DateTime.Now;
            using (var form = NewForm(what + ", please wait"))
            using (var timer = new Timer { Interval = 200 })
            {
                form.ControlBox = false;
                var layout = Column();
                layout.Controls.Add(Text(what + ". This can take a minute.", 460));
                form.Controls.Add(layout);
                Task task = null;
                timer.Tick += (s, e) =>
                {
                    if (task != null && task.IsCompleted)
                    {
                        timer.Stop();
                        form.Close();
                    }
                };
                form.Shown += (s, e) =>
                {
                    task = Task.Run(() =>
                    {
                        try
                        {
                            result = work();
                        }
                        catch (Exception ex)
                        {
                            failure = ex;
                        }
                    });
                    timer.Start();
                };
                form.ShowDialog();
                // Closed some other way (Alt+F4): wait for the work anyway, it can't be stopped half way
                task?.Wait();
            }
            AppLog.Write($"done: {what} ({(DateTime.Now - started).TotalSeconds:0.0} s){(failure != null ? ", failed: " + failure.Message : "")}");
            if (failure != null)
            {
                throw failure;
            }
            return result;
        }
    }
}
