using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--check") return Checks.Run(args[1]);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TimerWindow());
            return 0;
        }
    }

    internal sealed class TimerWindow : Form
    {
        private static readonly string[] Roles = { "top", "jg", "mid", "adc", "supp" };
        private static readonly string SettingsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlashVoz", "hotkey.txt");

        private readonly Button bindHotkey = new Button();
        private readonly ChoiceField teleport = new ChoiceField("Automático (rango)", "Equipado, sin mejora de top",
            "Gratis de la misión de top", "Equipado y mejorado por misión");
        private readonly ValueStepper haste = new ValueStepper("aceleración", 200);
        private readonly ValueStepper level = new ValueStepper("nivel para TP", 18);
        private readonly TextBox manual = new TextBox();
        private readonly TextBox output = new TextBox();
        private readonly Label status = new Label();
        private readonly Timer keyboard = new Timer { Interval = 15 };
        private readonly Timer expiration = new Timer { Interval = 250 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly ActiveTimings timings = new ActiveTimings();
        private readonly TimingClipboard clipboard = new TimingClipboard();
        private readonly RoleCard[] roleCards = new RoleCard[Roles.Length];
        private HotkeyCapture hotkeyCapture;
        private Keys hotkey = LoadHotkey();
        private Voice voice;
        private Microphone recording;
        private bool keyWasDown;
        private bool decoding;
        private bool clipboardPending;
        private int session;

        internal TimerWindow()
        {
            Text = "Frack’s Spell Timers";
            ClientSize = new Size(504, 490);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Background;
            ForeColor = Theme.Ink;
            Font = new Font("Segoe UI", 10);

            AddLabel("Frack's Spell Timers", 23, 16, 455, 42, 23, Theme.Ink, FontStyle.Bold);
            AddLabel("Tecla para hablar", 25, 68, 204, 25, 10, Theme.Muted, FontStyle.Bold);
            AddControl(bindHotkey, 302, 64, 176, 32);
            bindHotkey.Text = HotkeyCapture.Display(hotkey) + "  ·  Cambiar";
            bindHotkey.Click += (sender, args) => ToggleHotkeyCapture();

            AddLabel("Entrada manual", 25, 109, 440, 24, 10, Theme.Muted, FontStyle.Bold);
            AddTextField(manual, 25, 137, 324, 32);
            manual.Text = "13:22 jungla";
            manual.KeyPress += (sender, args) => { if (!char.IsControl(args.KeyChar)) Feedback.Key(); };
            manual.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter) return;
                args.SuppressKeyPress = true;
                CalculateManual();
            };
            var copy = new Button { Text = "Calcular y copiar" };
            AddControl(copy, 359, 137, 119, 32);
            Theme.StyleButton(copy, primary: true);
            copy.Click += (sender, args) => CalculateManual();

            AddLabel("Aceleración", 25, 184, 110, 25, 10, Theme.Muted);
            AddControl(haste, 139, 181, 90, 30);
            AddLabel("Nivel para TP", 259, 184, 116, 25, 10, Theme.Muted);
            AddControl(level, 388, 181, 90, 30);

            AddLabel("Teleport de top", 25, 224, 154, 26, 10, Theme.Muted);
            AddControl(teleport, 139, 224, 339, 29);
            teleport.AccessibleName = "Teleport de top";
            AddLabel("Timings activos", 25, 263, 280, 25, 10, Theme.Muted, FontStyle.Bold);
            var reset = new Button { Text = "Limpiar lista" };
            AddControl(reset, 372, 260, 106, 28);
            reset.Click += (sender, args) => ClearTimings();
            output.ReadOnly = true;
            output.TabStop = false;
            output.Multiline = true;
            output.AccessibleName = "Timings activos";
            output.Font = new Font("Consolas", 15, FontStyle.Bold);
            AddTextField(output, 25, 297, 453, 58);
            output.ForeColor = Theme.Accent;
            status.ForeColor = Theme.Muted;
            status.SetBounds(25, 360, 453, 23);
            Controls.Add(status);

            for (int i = 0; i < Roles.Length; i++)
            {
                var card = new RoleCard(Roles[i]);
                card.SetBounds(25 + i * 92, 384, 85, 96);
                Controls.Add(card);
                roleCards[i] = card;
            }

            keyboard.Tick += CheckKey;
            expiration.Tick += (sender, args) => RefreshExpirations();
            Shown += LoadVoice;
        }

        private async void LoadVoice(object sender, EventArgs args)
        {
            status.Text = "Preparando el reconocimiento de voz…";
            try
            {
                Voice result = await Task.Run(() => new Voice());
                if (IsDisposed)
                {
                    result.Dispose();
                    return;
                }
                voice = result;
                keyWasDown = HotkeyCapture.IsDown(hotkey);
                keyboard.Start();
                status.Text = "Listo para escuchar.";
            }
            catch (Exception error)
            {
                if (!IsDisposed) status.Text = error.Message;
            }
        }

        private async void CheckKey(object sender, EventArgs args)
        {
            if (hotkeyCapture != null)
            {
                Keys selected = hotkeyCapture.Read();
                if (selected != Keys.None) SaveHotkey(selected);
                return;
            }
            if (voice == null) return;

            bool down = HotkeyCapture.IsDown(hotkey);
            if (down == keyWasDown) return;
            keyWasDown = down;
            if (decoding) return;

            if (down)
            {
                try
                {
                    recording = new Microphone();
                    Feedback.Listening();
                    status.Text = "Escuchando…";
                }
                catch (InvalidOperationException error) { status.Text = error.Message; }
                return;
            }

            if (recording == null) return;
            decoding = true;
            Voice currentVoice = voice;
            TimeSpan reportedAt = clock.Elapsed;
            int currentSession = session;
            int selectedHaste = (int)haste.Value;
            Teleport selectedTeleport = (Teleport)teleport.SelectedIndex;
            int selectedLevel = (int)level.Value;
            try
            {
                byte[] audio;
                using (recording) { audio = recording.Finish(); }
                recording = null;
                if (audio.Length >= Microphone.Capacity)
                {
                    status.Text = "Usá una frase de menos de 8 segundos.";
                    return;
                }
                if (audio.Length < Microphone.SampleRate / 3)
                {
                    status.Text = "Mantené la tecla mientras decís la frase.";
                    return;
                }

                status.Text = "Reconociendo…";
                Command command = await Task.Run(() => currentVoice.Recognize(audio));
                if (IsDisposed || currentSession != session) return;
                if (command == null) status.Text = "No entendí la frase. Probá otra vez.";
                else Report(command, reportedAt, selectedHaste, selectedTeleport, selectedLevel);
            }
            catch (Exception error)
            {
                if (!IsDisposed && currentSession == session) status.Text = error.Message;
            }
            finally
            {
                recording = null;
                decoding = false;
                if (IsDisposed) currentVoice.Dispose();
            }
        }

        private void CalculateManual()
        {
            Command command;
            if (Command.TryParse(manual.Text, out command))
                Report(command, clock.Elapsed, haste.Value, (Teleport)teleport.SelectedIndex, level.Value);
            else
            {
                Feedback.Click();
                status.Text = "Escribí un tiempo válido y un rol, por ejemplo 13:22 jungla.";
            }
        }

        private void Report(Command command, TimeSpan reportedAt, int selectedHaste, Teleport selectedTeleport, int selectedLevel)
        {
            ReadyTime ready = Cooldowns.Calculate(command, selectedHaste, selectedTeleport, selectedLevel);
            timings.Expire(clock.Elapsed);
            timings.Report(command, ready, reportedAt);
            output.Text = timings.Text;
            bool copied = clipboard.Write(Handle, output.Text, onlyIfOwned: false);
            if (copied)
            {
                clipboardPending = false;
                Feedback.Copied();
            }
            status.Text = copied ? "Lista copiada." : "Portapapeles ocupado. Volvé a dictar o a enviar la entrada.";
            RefreshRoleCards(clock.Elapsed);
            UpdateExpirationTimer();
        }

        private void RefreshExpirations()
        {
            TimeSpan now = clock.Elapsed;
            if (timings.Expire(now))
            {
                output.Text = timings.Text;
                clipboardPending = true;
            }
            if (clipboardPending)
                clipboardPending = !clipboard.Write(Handle, output.Text, onlyIfOwned: true);
            if (WindowState != FormWindowState.Minimized) RefreshRoleCards(now);
            UpdateExpirationTimer();
        }

        private void ClearTimings()
        {
            session++;
            if (recording != null)
            {
                recording.Dispose();
                recording = null;
            }
            timings.Clear();
            output.Clear();
            RefreshRoleCards(clock.Elapsed);
            clipboardPending = !clipboard.Write(Handle, "", onlyIfOwned: true);
            status.Text = "Lista limpia.";
            Feedback.Clear();
            UpdateExpirationTimer();
        }

        private void UpdateExpirationTimer()
        {
            expiration.Enabled = timings.Count > 0 || clipboardPending;
        }

        private void RefreshRoleCards(TimeSpan now)
        {
            foreach (RoleCard card in roleCards) card.Update(timings, now);
        }

        private void ToggleHotkeyCapture()
        {
            Feedback.Click();
            if (hotkeyCapture != null)
            {
                EndHotkeyCapture();
                status.Text = "Cambio cancelado.";
                return;
            }

            if (recording != null) recording.Dispose();
            recording = null;
            hotkeyCapture = new HotkeyCapture();
            keyboard.Start();
            bindHotkey.Text = "Cancelar";
            status.Text = "Presioná la tecla que querés usar.";
        }

        private void EndHotkeyCapture()
        {
            hotkeyCapture = null;
            keyboard.Enabled = voice != null;
            keyWasDown = HotkeyCapture.IsDown(hotkey);
            bindHotkey.Text = HotkeyCapture.Display(hotkey) + "  ·  Cambiar";
        }

        private void SaveHotkey(Keys selected)
        {
            hotkey = selected;
            EndHotkeyCapture();
            Feedback.Change();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
                File.WriteAllText(SettingsFile, hotkey.ToString());
                status.Text = "Tecla guardada.";
            }
            catch (IOException) { status.Text = "La tecla se cambió para esta sesión."; }
            catch (UnauthorizedAccessException) { status.Text = "La tecla se cambió para esta sesión."; }
        }

        private static Keys LoadHotkey()
        {
            try
            {
                Keys saved;
                if (File.Exists(SettingsFile) && Enum.TryParse(File.ReadAllText(SettingsFile), out saved) &&
                    HotkeyCapture.IsKeyboardKey(saved)) return saved;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Keys.F8;
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (hotkeyCapture != null) return true;
            return base.ProcessCmdKey(ref message, keyData);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (roleCards != null && roleCards[Roles.Length - 1] != null && WindowState != FormWindowState.Minimized)
                RefreshRoleCards(clock.Elapsed);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                keyboard.Dispose();
                expiration.Dispose();
                if (recording != null) recording.Dispose();
                if (voice != null && !decoding) voice.Dispose();
            }
            base.Dispose(disposing);
        }

        private void AddLabel(string text, int x, int y, int width, int height, int size, Color color, FontStyle style = FontStyle.Regular)
        {
            var label = new Label { Text = text, ForeColor = color, Font = new Font("Segoe UI", size, style) };
            label.SetBounds(x, y, width, height);
            Controls.Add(label);
        }

        private void AddControl(Control control, int x, int y, int width, int height)
        {
            control.BackColor = Theme.Field;
            control.ForeColor = Theme.Ink;
            control.SetBounds(x, y, width, height);
            Button button = control as Button;
            if (button != null) Theme.StyleButton(button);
            Controls.Add(control);
        }

        private void AddTextField(TextBox text, int x, int y, int width, int height)
        {
            var field = new Panel { BackColor = Theme.Field };
            field.SetBounds(x, y, width, height);
            Controls.Add(field);
            text.BackColor = Theme.Field;
            text.ForeColor = Theme.Ink;
            text.BorderStyle = BorderStyle.None;
            field.Controls.Add(text);
            field.Resize += (sender, args) => PlaceTextField(field, text);
            PlaceTextField(field, text);
            field.Paint += (sender, args) =>
            {
                using (var border = new Pen(text.Focused ? Theme.Accent : Theme.Line))
                    args.Graphics.DrawRectangle(border, 0, 0, field.Width - 1, field.Height - 1);
            };
            text.GotFocus += (sender, args) => field.Invalidate();
            text.LostFocus += (sender, args) => field.Invalidate();
        }

        private static void PlaceTextField(Panel field, TextBox text)
        {
            int top = text.Multiline ? 7 : Math.Max(0, (field.Height - text.PreferredHeight) / 2);
            text.SetBounds(10, top, Math.Max(0, field.Width - 20), Math.Max(0, field.Height - top * 2));
        }
    }
}
