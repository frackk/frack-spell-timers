using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal sealed class RoleCard : Control
    {
        private readonly int lane;
        private readonly Font counterFont = new Font("Consolas", 14, FontStyle.Bold);
        private readonly Font captionFont = new Font("Segoe UI", 8);
        private static readonly Color Dim = Color.FromArgb(143, 157, 177);
        private static readonly Color Accent = Color.FromArgb(123, 222, 200);
        private string remaining = "—";
        private string spell = "";

        internal RoleCard(string role, int lane)
        {
            Text = role;
            this.lane = lane;
            BackColor = Color.FromArgb(28, 37, 51);
            DoubleBuffered = true;
            AccessibleName = role;
        }

        internal void Update(ActiveTimings timings, TimeSpan now)
        {
            string nextSpell;
            string nextTime = timings.Countdown(Text, now, out nextSpell);
            if (nextTime == remaining && nextSpell == spell) return;
            remaining = nextTime;
            spell = nextSpell;
            AccessibleDescription = spell.Length == 0 ? "Sin timing registrado" : spell + " " + remaining;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int center = Width / 2;
            int scale = Math.Max(1, DeviceDpi / 96);
            using (var pen = new Pen(Dim, 1.3f * scale))
            using (var fill = new SolidBrush(spell.Length == 0 ? Dim : Accent))
            {
                float x = center - 7 * scale;
                float y = 8 * scale;
                graphics.DrawRectangle(pen, x, y, 14 * scale, 14 * scale);
                if (lane == 1)
                    graphics.FillEllipse(fill, x + 4 * scale, y + 4 * scale, 6 * scale, 6 * scale);
                else
                {
                    int laneX = lane == 0 ? 1 : lane == 2 ? 5 : 9;
                    int laneY = lane == 0 ? 1 : lane == 2 ? 5 : 9;
                    graphics.FillRectangle(fill, x + laneX * scale, y + laneY * scale, 4 * scale, 4 * scale);
                    if (lane == 4) graphics.FillRectangle(fill, x + 4 * scale, y + 9 * scale, 3 * scale, 4 * scale);
                }
            }

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(graphics, Text.ToUpperInvariant(), captionFont, new Rectangle(0, 24 * scale, Width, 15 * scale), Dim, flags);
            TextRenderer.DrawText(graphics, remaining, counterFont, new Rectangle(0, 39 * scale, Width, 24 * scale), spell.Length == 0 ? Dim : Accent, flags);
            TextRenderer.DrawText(graphics, spell, captionFont, new Rectangle(0, 61 * scale, Width, 15 * scale), Dim, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                counterFont.Dispose();
                captionFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
