using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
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
        private static readonly Color Ink = Color.FromArgb(236, 240, 248);
        private static readonly Color Muted = Color.FromArgb(167, 181, 202);
        private static readonly Color Accent = Color.FromArgb(124, 232, 205);
        private static readonly Color PanelColor = Color.FromArgb(32, 42, 59);
        private static readonly Keys[] Hotkeys = { Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F10, Keys.F11, Keys.F12 };
        private static readonly string SettingsFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlashVoz", "hotkey.txt");

        private readonly ComboBox hotkey = new ComboBox();
        private readonly ComboBox teleport = new ComboBox();
        private readonly NumericUpDown haste = new NumericUpDown();
        private readonly NumericUpDown level = new NumericUpDown();
        private readonly TextBox manual = new TextBox();
        private readonly TextBox output = new TextBox();
        private readonly Label status = new Label();
        private readonly Timer keyboard = new Timer { Interval = 25 };
        private readonly Timer expiration = new Timer { Interval = 250 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly ActiveTimings timings = new ActiveTimings();
        private readonly TimingClipboard clipboard = new TimingClipboard();
        private Voice voice;
        private Microphone recording;
        private bool keyWasDown;
        private bool decoding;
        private bool clipboardPending;
        private int session;

        internal TimerWindow()
        {
            Text = "Frack’s Spell Timers";
            ClientSize = new Size(504, 548);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Color.FromArgb(21, 28, 42);
            ForeColor = Ink;
            Font = new Font("Segoe UI", 10);

            AddLabel("Frack’s Spell Timers", 23, 18, 455, 42, 25, Ink, FontStyle.Bold);
            AddLabel("Anotá los hechizos que viste usar en la Grieta.", 25, 65, 450, 26, 10, Muted);
            AddLabel("Tecla para hablar", 25, 111, 204, 25, 10, Ink, FontStyle.Bold);
            AddControl(hotkey, 372, 111, 106, 28);
            hotkey.Items.AddRange(Array.ConvertAll(Hotkeys, key => (object)key));
            hotkey.SelectedItem = LoadHotkey();
            hotkey.SelectedIndexChanged += HotkeyChanged;
            AddLabel("Mantenela, decí «trece veintidós jungla» y soltá.", 25, 146, 454, 27, 10, Muted);

            AddLabel("Probar por escrito", 25, 190, 440, 24, 10, Ink, FontStyle.Bold);
            AddControl(manual, 25, 219, 326, 30);
            manual.Text = "13:22 jungla";
            manual.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter) return;
                args.SuppressKeyPress = true;
                CalculateManual();
            };
            var copy = new Button { Text = "Calcular y copiar" };
            AddControl(copy, 359, 217, 119, 31);
            copy.Click += (sender, args) => CalculateManual();

            AddLabel("Aceleración de hechizos", 25, 267, 218, 25, 10, Ink);
            haste.Maximum = 200;
            AddControl(haste, 255, 267, 69, 30);
            AddLabel("0 si no hay", 338, 267, 140, 25, 9, Muted);

            AddLabel("Teleport de top", 25, 305, 154, 26, 10, Ink);
            AddControl(teleport, 177, 304, 301, 29);
            teleport.Items.AddRange(new object[] { "Automático (rango)", "Equipado, sin mejora de top", "Gratis de la misión de top", "Equipado y mejorado por misión" });
            teleport.SelectedIndex = 0;
            AddLabel("Nivel para Teleport", 25, 342, 210, 27, 10, Ink);
            level.Maximum = 18;
            AddControl(level, 255, 343, 69, 29);
            AddLabel("0 si se desconoce", 338, 341, 140, 27, 9, Muted);

            AddLabel("Timings activos", 25, 392, 280, 25, 10, Ink, FontStyle.Bold);
            var reset = new Button { Text = "Limpiar lista" };
            AddControl(reset, 372, 386, 106, 30);
            reset.Click += (sender, args) => ClearTimings();
            output.ReadOnly = true;
            output.TabStop = false;
            output.Multiline = true;
            output.ScrollBars = ScrollBars.Vertical;
            output.AccessibleName = "Timings activos";
            output.Font = new Font("Consolas", 15, FontStyle.Bold);
            AddControl(output, 25, 424, 453, 66);
            output.ForeColor = Accent;
            status.ForeColor = Muted;
            status.SetBounds(25, 503, 453, 42);
            Controls.Add(status);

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
                keyWasDown = IsHotkeyDown();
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
            bool down = IsHotkeyDown();
            if (down == keyWasDown) return;
            keyWasDown = down;
            if (decoding) return;

            if (down)
            {
                try
                {
                    recording = new Microphone();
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
                Report(command, clock.Elapsed, (int)haste.Value, (Teleport)teleport.SelectedIndex, (int)level.Value);
            else status.Text = "Escribí un tiempo válido y un rol, por ejemplo 13:22 jungla.";
        }

        private void Report(Command command, TimeSpan reportedAt, int selectedHaste, Teleport selectedTeleport, int selectedLevel)
        {
            ReadyTime ready = Cooldowns.Calculate(command, selectedHaste, selectedTeleport, selectedLevel);
            timings.Expire(clock.Elapsed);
            timings.Report(command, ready, reportedAt);
            output.Text = timings.Text;
            bool copied = clipboard.Write(Handle, output.Text, onlyIfOwned: false);
            clipboardPending = !copied;
            status.Text = copied ? "Lista copiada." : "Portapapeles ocupado. Volvé a dictar o a enviar la entrada.";
            UpdateExpirationTimer();
        }

        private void RefreshExpirations()
        {
            if (timings.Expire(clock.Elapsed))
            {
                output.Text = timings.Text;
                clipboardPending = true;
            }
            if (clipboardPending)
                clipboardPending = !clipboard.Write(Handle, output.Text, onlyIfOwned: true);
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
            clipboardPending = !clipboard.Write(Handle, "", onlyIfOwned: true);
            status.Text = "Lista limpia.";
            UpdateExpirationTimer();
        }

        private void UpdateExpirationTimer()
        {
            expiration.Enabled = timings.Count > 0 || clipboardPending;
        }

        private bool IsHotkeyDown() { return (GetAsyncKeyState((int)(Keys)hotkey.SelectedItem) & 0x8000) != 0; }

        private void HotkeyChanged(object sender, EventArgs args)
        {
            if (recording != null)
            {
                recording.Dispose();
                recording = null;
            }
            keyWasDown = IsHotkeyDown();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
                File.WriteAllText(SettingsFile, hotkey.SelectedItem.ToString());
                if (voice != null) status.Text = "Tecla guardada.";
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
                    Array.IndexOf(Hotkeys, saved) >= 0) return saved;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Keys.F8;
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
            control.BackColor = PanelColor;
            control.ForeColor = Ink;
            control.SetBounds(x, y, width, height);
            ComboBox combo = control as ComboBox;
            if (combo != null) combo.DropDownStyle = ComboBoxStyle.DropDownList;
            Button button = control as Button;
            if (button != null) button.FlatStyle = FlatStyle.Flat;
            Controls.Add(control);
        }

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int virtualKey);
    }
}
