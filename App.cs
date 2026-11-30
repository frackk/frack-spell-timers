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
        private readonly TextBox matchInput = new TextBox();
        private readonly Label status = new Label();
        private readonly Label clockStatus = new Label();
        private readonly Button syncButton = new Button { Text = "Auto LoL" };
        private readonly Timer keyboard = new Timer { Interval = 15 };
        private readonly Timer expiration = new Timer { Interval = 250 };
        private readonly Timer sync = new Timer { Interval = 1500 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly MatchClock matchClock = new MatchClock();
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
        private bool syncPending;
        private bool liveConnected;
        private int syncVersion;
        private int session;

        internal TimerWindow()
        {
            Text = "Frack’s Spell Timers";
            ClientSize = new Size(504, 546);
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

            AddLabel("Reloj de partida", 25, 107, 142, 25, 10, Theme.Muted, FontStyle.Bold);
            AddTextField(matchInput, 167, 102, 84, 32);
            matchInput.Text = "00:00";
            matchInput.AccessibleName = "Minuto y segundo de la partida";
            matchInput.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter) return;
                args.SuppressKeyPress = true;
                SetManualClock();
            };
            var adjust = new Button { Text = "Ajustar" };
            AddControl(adjust, 260, 102, 101, 32);
            adjust.Click += (sender, args) => SetManualClock();
            AddControl(syncButton, 370, 102, 108, 32);
            syncButton.Click += (sender, args) => ToggleLiveClock();
            clockStatus.ForeColor = Theme.Muted;
            clockStatus.SetBounds(25, 139, 453, 23);
            Controls.Add(clockStatus);
            RefreshClockLabel(null);

            AddLabel("Entrada manual", 25, 165, 440, 24, 10, Theme.Muted, FontStyle.Bold);
            AddTextField(manual, 25, 193, 324, 32);
            manual.Text = "13:22 jungla";
            manual.KeyPress += (sender, args) => { if (!char.IsControl(args.KeyChar)) Feedback.Key(); };
            manual.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter) return;
                args.SuppressKeyPress = true;
                CalculateManual();
            };
            var copy = new Button { Text = "Calcular y copiar" };
            AddControl(copy, 359, 193, 119, 32);
            Theme.StyleButton(copy, primary: true);
            copy.Click += (sender, args) => CalculateManual();

            AddLabel("Aceleración", 25, 240, 110, 25, 10, Theme.Muted);
            AddControl(haste, 139, 237, 90, 30);
            AddLabel("Nivel para TP", 259, 240, 116, 25, 10, Theme.Muted);
            AddControl(level, 388, 237, 90, 30);

            AddLabel("Teleport de top", 25, 280, 154, 26, 10, Theme.Muted);
            AddControl(teleport, 139, 280, 339, 29);
            teleport.AccessibleName = "Teleport de top";
            AddLabel("Timings activos", 25, 319, 230, 25, 10, Theme.Muted, FontStyle.Bold);
            var copyList = new Button { Text = "Copiar lista" };
            AddControl(copyList, 262, 316, 101, 28);
            copyList.Click += (sender, args) => { RefreshExpirations(); CopyList(); };
            var reset = new Button { Text = "Limpiar lista" };
            AddControl(reset, 372, 316, 106, 28);
            reset.Click += (sender, args) => ClearTimings();
            output.ReadOnly = true;
            output.TabStop = false;
            output.Multiline = true;
            output.AccessibleName = "Timings activos";
            output.Font = new Font("Consolas", 15, FontStyle.Bold);
            AddTextField(output, 25, 353, 453, 58);
            output.ForeColor = Theme.Accent;
            status.ForeColor = Theme.Muted;
            status.SetBounds(25, 416, 453, 23);
            Controls.Add(status);

            for (int i = 0; i < Roles.Length; i++)
            {
                var card = new RoleCard(Roles[i]);
                card.SetBounds(25 + i * 92, 440, 85, 96);
                Controls.Add(card);
                roleCards[i] = card;
            }

            keyboard.Tick += CheckKey;
            expiration.Tick += (sender, args) => RefreshExpirations();
            sync.Tick += ReadLiveClock;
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
            RefreshExpirations();
            TimeSpan? now = matchClock.Current(clock.Elapsed);
            if (now.HasValue && now.Value.TotalSeconds >= ready.Latest)
            {
                status.Text = "Ese hechizo ya está disponible según el reloj.";
                return;
            }
            timings.Report(command, ready, reportedAt);
            output.Text = timings.Text;
            CopyList();
            RefreshRoleCards(now);
        }

        private void CopyList()
        {
            if (output.TextLength == 0)
            {
                Feedback.Click();
                status.Text = "La lista está vacía.";
                return;
            }
            bool copied = clipboard.Write(Handle, output.Text, onlyIfOwned: false);
            if (copied)
            {
                clipboardPending = false;
                Feedback.Copied();
            }
            status.Text = copied ? "Lista copiada." : "Portapapeles ocupado. Probá con Copiar lista.";
            UpdateExpirationTimer();
        }

        private void RefreshExpirations()
        {
            TimeSpan? now = matchClock.Current(clock.Elapsed);
            if (now.HasValue && timings.Expire(now.Value))
            {
                output.Text = timings.Text;
                clipboardPending = true;
            }
            if (clipboardPending)
                clipboardPending = !clipboard.Write(Handle, output.Text, onlyIfOwned: true);
            if (WindowState != FormWindowState.Minimized) RefreshRoleCards(now);
            RefreshClockLabel(now);
            UpdateExpirationTimer();
        }

        private void ClearTimings(bool notify = true)
        {
            session++;
            if (recording != null)
            {
                recording.Dispose();
                recording = null;
            }
            timings.Clear();
            output.Clear();
            RefreshRoleCards(matchClock.Current(clock.Elapsed));
            clipboardPending = !clipboard.Write(Handle, "", onlyIfOwned: true);
            if (notify)
            {
                status.Text = "Lista limpia.";
                Feedback.Clear();
            }
            UpdateExpirationTimer();
        }

        private void UpdateExpirationTimer()
        {
            expiration.Enabled = matchClock.IsManual || clipboardPending;
        }

        private void RefreshRoleCards(TimeSpan? now)
        {
            foreach (RoleCard card in roleCards) card.Update(timings, now);
        }

        private void SetManualClock()
        {
            TimeSpan at;
            if (!MatchClock.TryParse(matchInput.Text, out at))
            {
                clockStatus.Text = "Ingresá el tiempo de la partida, por ejemplo 14:02.";
                return;
            }
            SetAutoSync(false);
            matchClock.SetManual(at, clock.Elapsed);
            Feedback.Change();
            RefreshExpirations();
        }

        private void ToggleLiveClock()
        {
            bool enable = !sync.Enabled;
            matchClock.Clear();
            SetAutoSync(enable);
            Feedback.Click();
            RefreshExpirations();
            if (enable) ReadLiveClock(this, EventArgs.Empty);
        }

        private void SetAutoSync(bool enable)
        {
            syncVersion++;
            liveConnected = false;
            sync.Enabled = enable;
            Theme.StyleButton(syncButton, primary: enable);
        }

        private async void ReadLiveClock(object sender, EventArgs args)
        {
            if (syncPending) return;
            syncPending = true;
            int version = syncVersion;
            try
            {
                TimeSpan? observed = await Task.Run(() => LiveMatchClock.Read());
                if (IsDisposed || version != syncVersion) return;
                liveConnected = observed.HasValue;
                if (observed.HasValue && matchClock.SetLive(observed.Value)) ClearTimings(notify: false);
                RefreshExpirations();
            }
            finally { syncPending = false; }
        }

        private void RefreshClockLabel(TimeSpan? now)
        {
            string message;
            if (now.HasValue)
            {
                string time = MatchClock.Format((int)now.Value.TotalSeconds);
                message = time + (matchClock.IsManual ? "  ·  Manual" : liveConnected ? "  ·  Sincronizado con LoL" : "  ·  Sin conexión, reloj detenido");
            }
            else message = sync.Enabled ? "Esperando una partida de LoL…" : "Ajustá el reloj o activá Auto LoL.";
            if (clockStatus.Text != message) clockStatus.Text = message;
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
                RefreshRoleCards(matchClock.Current(clock.Elapsed));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                keyboard.Dispose();
                expiration.Dispose();
                sync.Dispose();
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
