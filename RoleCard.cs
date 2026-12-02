using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal sealed class RoleCard : Control
    {
        private readonly Bitmap icon;
        private Bitmap portrait;
        private EnemyChampion champion;
        private readonly Font counterFont = new Font("Consolas", 15, FontStyle.Bold);
        private readonly Font captionFont = new Font("Segoe UI", 8);
        private string remaining = "—";
        private string spell = "";

        internal RoleCard(string role)
        {
            Text = role;
            icon = LoadIcon(role);
            BackColor = Theme.Field;
            DoubleBuffered = true;
            AccessibleName = role;
        }

        private static Bitmap LoadIcon(string role)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media", "Roles", role + ".png");
            try
            {
                if (!File.Exists(path)) return null;
                using (var image = Image.FromFile(path)) return new Bitmap(image);
            }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal void SetChampion(EnemyChampion selected)
        {
            if (champion != null && selected != null && champion.Id == selected.Id && champion.Name == selected.Name) return;
            champion = selected;
            if (portrait != null) portrait.Dispose();
            portrait = null;
            AccessibleName = champion == null ? Text : Text + " · " + champion.Name;
            Invalidate();
        }

        internal void SetPortrait(byte[] bytes)
        {
            Bitmap image;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (var source = Image.FromStream(stream)) image = new Bitmap(source);
            }
            catch (ArgumentException) { return; }
            if (portrait != null) portrait.Dispose();
            portrait = image;
            Invalidate();
        }

        internal void Update(ActiveTimings timings, TimeSpan? now)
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
            bool active = spell.Length > 0;
            using (var border = new Pen(Theme.Line))
                graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int portraitSize = ScaleY(34);
            if (portrait != null)
                graphics.DrawImage(portrait, (Width - portraitSize) / 2, ScaleY(5), portraitSize, portraitSize);
            if (icon != null)
            {
                int size = ScaleY(portrait == null ? 29 : 15);
                int width = Math.Max(1, size * icon.Width / Math.Max(icon.Width, icon.Height));
                int height = Math.Max(1, size * icon.Height / Math.Max(icon.Width, icon.Height));
                int left = (Width - size) / 2;
                int top = ScaleY(9);
                if (portrait != null)
                {
                    left = (Width + portraitSize) / 2 - ScaleY(8);
                    top = ScaleY(23);
                    using (var badge = new SolidBrush(Theme.Field))
                        graphics.FillRectangle(badge, left, top, size, size);
                }
                graphics.DrawImage(icon, left + (size - width) / 2, top + (size - height) / 2, width, height);
            }

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            string heading = portrait == null && champion != null ? champion.Name : Text.ToUpperInvariant();
            TextRenderer.DrawText(graphics, heading, captionFont, new Rectangle(2, ScaleY(40), Width - 4, ScaleY(16)), Theme.Muted, flags);
            TextRenderer.DrawText(graphics, remaining, counterFont, new Rectangle(0, ScaleY(55), Width, ScaleY(25)), active ? Theme.Accent : Theme.Muted, flags);
            TextRenderer.DrawText(graphics, spell, captionFont, new Rectangle(0, ScaleY(79), Width, ScaleY(16)), Theme.Muted, flags);
        }

        private int ScaleY(int pixels) { return Height * pixels / 96; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                counterFont.Dispose();
                captionFont.Dispose();
                if (icon != null) icon.Dispose();
                if (portrait != null) portrait.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
