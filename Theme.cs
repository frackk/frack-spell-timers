using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal static class Theme
    {
        internal static readonly Color Background = Color.FromArgb(16, 22, 32);
        internal static readonly Color Field = Color.FromArgb(24, 33, 46);
        internal static readonly Color Line = Color.FromArgb(43, 58, 77);
        internal static readonly Color Ink = Color.FromArgb(235, 241, 249);
        internal static readonly Color Muted = Color.FromArgb(154, 171, 194);
        internal static readonly Color Accent = Color.FromArgb(119, 216, 193);

        internal static void StyleButton(Button button, bool primary = false)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.BackColor = primary ? Color.FromArgb(34, 65, 63) : Field;
            button.ForeColor = primary ? Accent : Ink;
            button.FlatAppearance.BorderColor = primary ? Color.FromArgb(57, 101, 94) : Line;
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(41, 81, 76) : Color.FromArgb(34, 47, 66);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(39, 57, 75);
            button.Cursor = Cursors.Hand;
        }

    }

    internal sealed class ChoiceField : Button
    {
        private readonly ContextMenuStrip choices = new ContextMenuStrip
        {
            BackColor = Theme.Field, ForeColor = Theme.Ink, ShowImageMargin = false, ShowCheckMargin = false,
            Padding = new Padding(1), DropShadowEnabled = false, Renderer = new ChoiceMenuRenderer()
        };

        internal ChoiceField(params string[] labels)
        {
            TextAlign = ContentAlignment.MiddleLeft;
            Padding = new Padding(7, 0, 18, 0);
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem(labels[i]) { ForeColor = Theme.Ink };
                item.Click += (sender, args) =>
                {
                    SelectedIndex = index;
                    Text = labels[index];
                    Feedback.Change();
                };
                choices.Items.Add(item);
            }
            Text = labels[0];
            Click += (sender, args) =>
            {
                Feedback.Click();
                choices.MinimumSize = new Size(Width, 0);
                choices.Show(this, new Point(0, Height));
            };
        }

        internal int SelectedIndex { get; private set; }

        protected override void OnPaint(PaintEventArgs args)
        {
            var graphics = args.Graphics;
            graphics.Clear(Theme.Field);
            using (var border = new Pen(Focused ? Theme.Muted : Theme.Line))
                graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(graphics, Text, Font, new Rectangle(10, 0, Math.Max(0, Width - 36), Height),
                Theme.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            int x = Width - 15;
            int y = Height / 2;
            using (var pen = new Pen(Theme.Muted, 1.4f))
            {
                graphics.DrawLine(pen, x - 4, y - 2, x, y + 2);
                graphics.DrawLine(pen, x, y + 2, x + 4, y - 2);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) choices.Dispose();
            base.Dispose(disposing);
        }

        private sealed class ChoiceMenuRenderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs args)
            {
                using (var brush = new SolidBrush(Theme.Field)) args.Graphics.FillRectangle(brush, args.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs args)
            {
                var window = args.ToolStrip.ClientRectangle;
                using (var pen = new Pen(Theme.Line)) args.Graphics.DrawRectangle(pen, 0, 0, window.Width - 1, window.Height - 1);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs args)
            {
                Color color = args.Item.Selected ? Color.FromArgb(37, 58, 70) : Theme.Field;
                using (var brush = new SolidBrush(color)) args.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, args.Item.Size));
            }
        }
    }

    internal sealed class ValueStepper : UserControl
    {
        private readonly TextBox number = new TextBox();
        private readonly Button minus = new Button { Text = "−" };
        private readonly Button plus = new Button { Text = "+" };
        private readonly int maximum;

        internal ValueStepper(string caption, int maximum)
        {
            this.maximum = maximum;
            TabStop = false;
            BackColor = Theme.Field;
            number.BorderStyle = BorderStyle.None;
            number.TextAlign = HorizontalAlignment.Center;
            number.BackColor = Theme.Field;
            number.ForeColor = Theme.Ink;
            number.AccessibleName = caption;
            number.Text = "0";
            number.MaxLength = maximum.ToString(CultureInfo.InvariantCulture).Length;
            number.KeyPress += (sender, args) =>
            {
                if (char.IsControl(args.KeyChar)) return;
                args.Handled = args.KeyChar < '0' || args.KeyChar > '9';
                if (!args.Handled) Feedback.Key();
            };
            number.KeyDown += (sender, args) =>
            {
                if (args.KeyCode == Keys.Up) Step(1);
                else if (args.KeyCode == Keys.Down) Step(-1);
                else if (args.KeyCode == Keys.Enter) SetValue(Value);
                else return;
                args.SuppressKeyPress = true;
            };
            number.Leave += (sender, args) => SetValue(Value);
            minus.AccessibleName = "Bajar " + caption;
            plus.AccessibleName = "Subir " + caption;
            Theme.StyleButton(minus);
            Theme.StyleButton(plus);
            minus.Click += (sender, args) => Step(-1);
            plus.Click += (sender, args) => Step(1);
            Controls.AddRange(new Control[] { minus, number, plus });
            LayoutParts();
        }

        internal int Value
        {
            get
            {
                int value;
                return int.TryParse(number.Text, out value) ? Math.Min(maximum, Math.Max(0, value)) : 0;
            }
        }

        private void Step(int delta)
        {
            int previous = Value;
            int next = Math.Min(maximum, Math.Max(0, previous + delta));
            SetValue(next);
            if (next != previous) Feedback.Change();
            else Feedback.Click();
        }

        private void SetValue(int value) { number.Text = value.ToString(CultureInfo.InvariantCulture); }

        protected override void OnResize(EventArgs args)
        {
            base.OnResize(args);
            if (number != null) LayoutParts();
        }

        private void LayoutParts()
        {
            int edge = Math.Min(Height, Width / 3);
            minus.SetBounds(0, 0, edge, Height);
            plus.SetBounds(Width - edge, 0, edge, Height);
            number.SetBounds(edge + 1, Math.Max(0, (Height - number.PreferredHeight) / 2), Math.Max(0, Width - 2 * edge - 2), number.PreferredHeight);
        }
    }
}
