using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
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
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            if (args.Length == 3 && args[0] == "--check-voice") return Checks.CheckDictation(args[1], args[2]);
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
        private static readonly string TypeSettingsFile = Path.Combine(Path.GetDirectoryName(SettingsFile), "copy-key.txt");

        private readonly Button bindHotkey = new Button();
        private readonly Button bindTypeKey = new Button();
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
        private readonly Timer sync = new Timer { Interval = 1000 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly MatchClock matchClock = new MatchClock();
        private readonly ActiveTimings timings = new ActiveTimings();
        private readonly TimingClipboard clipboard = new TimingClipboard();
        private readonly TypingHotkey typingHotkey;
        private readonly RoleCard[] roleCards = new RoleCard[Roles.Length];
        private readonly ToolTip roleToolTip = new ToolTip();
        private ChampionLineup lineup = ChampionLineup.Empty;
        private TimeSpan nextLineupCheck;
        private HotkeyCapture hotkeyCapture;
        private bool captureTypeKey;
        private Keys hotkey = LoadHotkey(SettingsFile, Keys.F8);
        private Keys typeKey = LoadHotkey(TypeSettingsFile, Keys.None);
        private ICommandVoice voice;
        private readonly System.Threading.CancellationTokenSource voiceStop = new System.Threading.CancellationTokenSource();
        private Microphone recording;
        private bool keyWasDown;
        private readonly Timer releaseTail = new Timer { Interval = 170 };
        private Task decodeQueue = Task.FromResult(0);
        private bool typing;
        private bool clipboardPending;
        private bool syncPending;
        private bool liveConnected;
        private LeaguePhase livePhase;
        private bool liveTlsError;
        private int syncVersion;
        private int session;

        internal TimerWindow()
        {
            typingHotkey = new TypingHotkey(target =>
            {
                if (IsHandleCreated && !Disposing && !IsDisposed)
                    BeginInvoke((Action)(() => TypeTimings(target)));
            });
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
            AddLabel("Atajos", 25, 68, 98, 25, 10, Theme.Muted, FontStyle.Bold);
            AddControl(bindHotkey, 138, 64, 164, 32);
            AddControl(bindTypeKey, 310, 64, 168, 32);
            bindHotkey.AccessibleName = "Configurar tecla de voz";
            bindTypeKey.AccessibleName = "Configurar tecla para escribir los timings";
            UpdateKeyLabels();
            bindHotkey.Click += (sender, args) => ToggleHotkeyCapture(forTyping: false);
            bindTypeKey.Click += (sender, args) => ToggleHotkeyCapture(forTyping: true);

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

            AddLabel("Teleport de top", 25, 280, 120, 29, 10, Theme.Muted).TextAlign = ContentAlignment.MiddleLeft;
            AddControl(teleport, 155, 280, 323, 29);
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
            status.AutoEllipsis = true;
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
            releaseTail.Tick += (sender, args) => FinishCapture();
            expiration.Tick += (sender, args) => RefreshExpirations();
            sync.Tick += ReadLiveClock;
            Shown += LoadVoice;
            Shown += (sender, args) =>
            {
                if (!typingHotkey.SetKey(typeKey)) status.Text = "Windows no pudo activar el atajo de escritura.";
                SetAutoSync(true);
                RefreshExpirations();
                ReadLiveClock(this, EventArgs.Empty);
            };
        }

        private async void LoadVoice(object sender, EventArgs args)
        {
            status.Text = "Preparando el reconocimiento de voz…";
            try
            {
                IProgress<string> progress = new Progress<string>(message =>
                {
                    if (!IsDisposed && !Disposing && voice == null) status.Text = message;
                });
                var stop = voiceStop.Token;
                ICommandVoice result = await Task.Run(() => new WhisperVoice(WhisperFiles.Prepare(progress.Report, stop), stop));
                if (IsDisposed)
                {
                    result.Dispose();
                    return;
                }
                voice = result;
                keyWasDown = HotkeyCapture.IsDown(hotkey);
                keyboard.Start();
                try { recording = new Microphone(); }
                catch (InvalidOperationException) { /* Se vuelve a abrir al pulsar si cambia el dispositivo. */ }
                status.Text = "Whisper listo para escuchar.";
            }
            catch (Exception error)
            {
                if (!IsDisposed && !Disposing) status.Text = "Voz sin preparar. Reabrí para reintentar. " + error.Message;
            }
        }

        private void CheckKey(object sender, EventArgs args)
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
            if (!down)
            {
                if (recording != null && recording.Active) releaseTail.Start();
                return;
            }

            if (releaseTail.Enabled) FinishCapture();
            try
            {
                if (recording == null) recording = new Microphone();
                recording.Start();
                Feedback.Listening();
                status.Text = "Escuchando.";
            }
            catch (InvalidOperationException error)
            {
                CloseMicrophone();
                status.Text = error.Message;
            }
        }

        private void FinishCapture()
        {
            releaseTail.Stop();
            if (recording == null || !recording.Active) return;
            try
            {
                byte[] audio = recording.Finish();
                if (audio.Length >= Microphone.Capacity)
                {
                    status.Text = "Usá una frase de menos de 8 segundos.";
                    return;
                }
                TimeSpan? gameTime = liveConnected ? matchClock.Confirmed(clock.Elapsed) : null;
                decodeQueue = DecodeAfter(decodeQueue, audio, lineup, gameTime, session, clock.Elapsed,
                    (int)haste.Value, (Teleport)teleport.SelectedIndex, (int)level.Value);
            }
            catch (InvalidOperationException error)
            {
                CloseMicrophone();
                status.Text = error.Message;
            }
        }

        private async Task DecodeAfter(Task previous, byte[] audio, ChampionLineup rivals, TimeSpan? gameTime,
            int captureSession, TimeSpan reportedAt, int selectedHaste, Teleport selectedTeleport, int selectedLevel)
        {
            try
            {
                await previous;
                if (IsDisposed || Disposing || captureSession != session) return;
                status.Text = "Reconociendo.";
                Command command = await Task.Run(() => voice.Recognize(audio, rivals, gameTime));
                if (IsDisposed || Disposing || captureSession != session) return;
                if (command != null)
                {
                    Report(command, reportedAt, selectedHaste, selectedTeleport, selectedLevel);
                    status.Text = MatchClock.Format(command.UsedAt) + " " + command.Role + " " + command.Spell + " · " + status.Text;
                }
                else status.Text = voice.Status;
            }
            catch (Exception error)
            {
                if (!IsDisposed && !Disposing && captureSession == session) status.Text = error.Message;
            }
        }

        private void CloseMicrophone()
        {
            releaseTail.Stop();
            if (recording != null) recording.Dispose();
            recording = null;
        }

        private void CalculateManual()
        {
            Command command;
            if (VoiceSyntax.TryParse(manual.Text, lineup, out command))
                Report(command, clock.Elapsed, haste.Value, (Teleport)teleport.SelectedIndex, level.Value);
            else
            {
                Feedback.Click();
                status.Text = "Ingresá un tiempo y un rol o campeón rival, por ejemplo 13:22 jungla.";
            }
        }

        private void Report(Command command, TimeSpan reportedAt, int selectedHaste, Teleport selectedTeleport, int selectedLevel)
        {
            ReadyTime ready = Cooldowns.Calculate(command, selectedHaste, selectedTeleport, selectedLevel);
            RefreshExpirations();
            TimeSpan elapsed = clock.Elapsed;
            TimeSpan? confirmed = matchClock.Confirmed(elapsed);
            if (confirmed.HasValue && confirmed.Value.TotalSeconds >= ready.Latest)
            {
                status.Text = "Ese hechizo ya está disponible según el reloj.";
                return;
            }
            timings.Report(command, ready, reportedAt);
            output.Text = timings.Text;
            CopyList();
            RefreshRoleCards(matchClock.Current(elapsed));
        }

        private bool CopyList()
        {
            if (output.TextLength == 0)
            {
                Feedback.Click();
                status.Text = "La lista está vacía.";
                return false;
            }
            bool copied = clipboard.Write(Handle, output.Text, onlyIfOwned: false);
            if (copied)
            {
                clipboardPending = false;
                Feedback.Copied();
            }
            status.Text = copied ? "Lista copiada." : "Portapapeles ocupado. Probá con Copiar lista.";
            UpdateExpirationTimer();
            return copied;
        }

        private void RefreshExpirations()
        {
            TimeSpan elapsed = clock.Elapsed;
            TimeSpan? now = matchClock.Current(elapsed);
            TimeSpan? confirmed = matchClock.Confirmed(elapsed);
            if (confirmed.HasValue && timings.Expire(confirmed.Value))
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
            if (recording != null && recording.Active) CloseMicrophone();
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
            expiration.Enabled = matchClock.IsManual || liveConnected || clipboardPending;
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
            livePhase = LeaguePhase.Unknown;
            liveTlsError = false;
            nextLineupCheck = TimeSpan.Zero;
            SetLineup(ChampionLineup.Empty);
            sync.Enabled = enable;
            Theme.StyleButton(syncButton, primary: enable);
        }

        private async void ReadLiveClock(object sender, EventArgs args)
        {
            if (syncPending) return;
            syncPending = true;
            int version = syncVersion;
            TimeSpan elapsed = clock.Elapsed;
            TimeSpan? previousTime = matchClock.Confirmed(elapsed);
            bool needsLineup = !lineup.IsComplete && elapsed >= nextLineupCheck;
            try
            {
                MatchObservation observed = await Task.Run(() => LiveMatchClock.Observe(needsLineup, previousTime));
                if (IsDisposed || version != syncVersion) return;
                liveConnected = observed.Time.HasValue;
                livePhase = observed.Phase;
                liveTlsError = observed.TlsFailed;
                if (liveConnected)
                {
                    if (matchClock.SetLive(observed.Time.Value, clock.Elapsed))
                    {
                        ClearTimings(notify: false);
                        SetLineup(ChampionLineup.Empty);
                        nextLineupCheck = TimeSpan.Zero;
                    }
                    if (observed.LineupChecked)
                    {
                        nextLineupCheck = clock.Elapsed + TimeSpan.FromSeconds(5);
                        if (observed.Lineup != null) SetLineup(observed.Lineup);
                    }
                }
                else if (livePhase == LeaguePhase.Ended || livePhase == LeaguePhase.Lobby || livePhase == LeaguePhase.Draft)
                {
                    if (matchClock.Confirmed(clock.Elapsed).HasValue)
                    {
                        matchClock.Clear();
                        ClearTimings(notify: false);
                    }
                    SetLineup(ChampionLineup.Empty);
                    nextLineupCheck = TimeSpan.Zero;
                }
                else matchClock.FreezeLive();
                RefreshExpirations();
            }
            finally { syncPending = false; }
        }

        private async void SetLineup(ChampionLineup next)
        {
            if (lineup.Signature == next.Signature) return;
            lineup = next;
            foreach (RoleCard card in roleCards)
            {
                EnemyChampion champion = next.ForRole(card.Text);
                card.SetChampion(champion);
                roleToolTip.SetToolTip(card, champion == null ? "" : champion.Name);
            }
            if (next.Signature.Length == 0) return;
            var portraits = await Task.Run(() => ChampionPortraits.Load(next));
            if (IsDisposed || lineup != next) return;
            foreach (RoleCard card in roleCards)
            {
                EnemyChampion champion = next.ForRole(card.Text);
                byte[] image;
                if (champion != null && portraits.TryGetValue(champion.Id, out image)) card.SetPortrait(image);
            }
        }

        private void RefreshClockLabel(TimeSpan? now)
        {
            string message;
            if (now.HasValue)
            {
                string time = MatchClock.Format((int)now.Value.TotalSeconds);
                message = time + (matchClock.IsManual ? "  ·  Manual" : liveConnected ? "  ·  Sincronizado con LoL" : "  ·  Sin conexión, reloj detenido");
            }
            else if (!sync.Enabled) message = "Ajustá el reloj o activá Auto LoL.";
            else if (liveTlsError) message = "No se pudo validar la conexión al reloj de LoL.";
            else if (livePhase == LeaguePhase.Draft) message = "Selección de campeón · esperando el reloj.";
            else if (livePhase == LeaguePhase.Loading || livePhase == LeaguePhase.InGame) message = "Partida detectada · esperando el primer tiempo.";
            else if (livePhase == LeaguePhase.Ended) message = "Partida finalizada.";
            else if (livePhase == LeaguePhase.Lobby) message = "Cliente conectado · esperando una partida.";
            else message = "Buscando League of Legends…";
            if (clockStatus.Text != message) clockStatus.Text = message;
        }

        private async void TypeTimings(TypingTarget target)
        {
            if (IsDisposed || hotkeyCapture != null || typing) return;
            string message = timings.TextAt(matchClock.Confirmed(clock.Elapsed));
            if (message.Length == 0)
            {
                status.Text = "La lista está vacía.";
                return;
            }

            typing = true;
            TypingResult result;
            bool capsLock = IsKeyLocked(Keys.CapsLock);
            try { result = await Task.Run(() => TextTyping.Type(target, message, capsLock)); }
            finally { typing = false; }

            if (IsDisposed) return;
            if (result == TypingResult.Complete) status.Text = "Timings enviados al campo activo.";
            else if (result == TypingResult.Interrupted) status.Text = "Escritura interrumpida. Revisá el borrador.";
            else status.Text = "No se pudo escribir en esa ventana.";
        }

        private void ToggleHotkeyCapture(bool forTyping)
        {
            Feedback.Click();
            if (hotkeyCapture != null)
            {
                EndHotkeyCapture();
                status.Text = "Cambio cancelado.";
                return;
            }

            typingHotkey.SetKey(Keys.None);
            CloseMicrophone();
            hotkeyCapture = new HotkeyCapture();
            captureTypeKey = forTyping;
            keyboard.Start();
            (forTyping ? bindTypeKey : bindHotkey).Text = "Cancelar";
            status.Text = "Presioná la tecla que querés usar.";
        }

        private bool EndHotkeyCapture()
        {
            hotkeyCapture = null;
            keyboard.Enabled = voice != null;
            keyWasDown = HotkeyCapture.IsDown(hotkey);
            UpdateKeyLabels();
            return typingHotkey.SetKey(typeKey);
        }

        private void UpdateKeyLabels()
        {
            bindHotkey.Text = "Voz  ·  " + HotkeyCapture.Display(hotkey);
            bindTypeKey.Text = "Escribir  ·  " + (typeKey == Keys.None ? "Asignar" : HotkeyCapture.Display(typeKey));
        }

        private void SaveHotkey(Keys selected)
        {
            if (selected == (captureTypeKey ? hotkey : typeKey))
            {
                status.Text = "Elegí una tecla distinta para el otro atajo.";
                return;
            }
            if (captureTypeKey) typeKey = selected;
            else hotkey = selected;
            string path = captureTypeKey ? TypeSettingsFile : SettingsFile;
            bool typingReady = EndHotkeyCapture();
            Feedback.Change();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, selected.ToString());
                status.Text = typingReady ? "Tecla guardada." : "Tecla guardada. Windows no pudo activar la escritura.";
            }
            catch (IOException) { status.Text = "La tecla se cambió para esta sesión."; }
            catch (UnauthorizedAccessException) { status.Text = "La tecla se cambió para esta sesión."; }
        }

        private static Keys LoadHotkey(string path, Keys fallback)
        {
            try
            {
                Keys saved;
                if (File.Exists(path) && Enum.TryParse(File.ReadAllText(path), out saved) &&
                    HotkeyCapture.IsKeyboardKey(saved)) return saved;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return fallback;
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
                voiceStop.Cancel();
                keyboard.Dispose();
                expiration.Dispose();
                sync.Dispose();
                typingHotkey.Dispose();
                roleToolTip.Dispose();
                CloseMicrophone();
                releaseTail.Dispose();
                if (voice != null)
                {
                    if (decodeQueue.IsCompleted) voice.Dispose();
                    else decodeQueue.ContinueWith(done => voice.Dispose(), TaskScheduler.Default);
                }
            }
            base.Dispose(disposing);
        }

        private Label AddLabel(string text, int x, int y, int width, int height, int size, Color color, FontStyle style = FontStyle.Regular)
        {
            var label = new Label { Text = text, ForeColor = color, Font = new Font("Segoe UI", size, style) };
            label.SetBounds(x, y, width, height);
            Controls.Add(label);
            return label;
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
