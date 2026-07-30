using DiscordAfkMute.Core.Models;
using DiscordAfkMute.Core.Services;

namespace DiscordAfkMute.UI;

/// <summary>
/// Главное окно настроек и управления. Запускает цикл мониторинга AFK в фоновой задаче
/// и передаёт обновления статуса в поток UI через <see cref="Control.BeginInvoke"/>.
/// </summary>
public sealed class MainForm : Form
{
    // ── сервисы ───────────────────────────────────────────────────────────────
    private readonly ISettingsProvider _settingsProvider;
    private readonly IAfkMonitorService _monitorService;
    private readonly IDiscordService _discordService;
    private readonly IStartupService _startupService;
    private readonly IElevationService _elevationService;
    private readonly ILogService _logService;

    // ── цикл мониторинга ──────────────────────────────────────────────────────
    private CancellationTokenSource _monitorCts = new();
    private Task _monitorTask = Task.CompletedTask;

    // ── трей ──────────────────────────────────────────────────────────────────
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _trayMenu;

    // ── элементы управления ───────────────────────────────────────────────────
    private readonly CheckBox _chkMonitoring;
    private readonly NumericUpDown _nudAfkTimeout;
    private readonly NumericUpDown _nudPollingInterval;
    private readonly TextBox _txtHotkey;
    private readonly CheckBox _chkAutoUnmute;
    private readonly CheckBox _chkStartWithWindows;
    private readonly CheckBox _chkStartMinimized;
    private readonly CheckBox _chkRunAsAdmin;
    private readonly Button _btnSave;
    private readonly Button _btnCheckDiscord;
    private readonly Button _btnMute;
    private readonly Button _btnUnmute;
    private readonly Label _lblAppRightsValue;
    private readonly Label _lblDiscordAccessValue;
    private readonly Label _lblMicCaption;
    private readonly Label _lblMicStateValue;
    private readonly Label _lblStatus;
    private readonly System.Windows.Forms.Timer _micRefreshTimer;

    /// <summary>Сочетание клавиш, выбранное в интерфейсе, но ещё не сохранённое.</summary>
    private MuteHotkey _pendingHotkey = new();

    public MainForm(
        ISettingsProvider settingsProvider,
        IAfkMonitorService monitorService,
        IDiscordService discordService,
        IStartupService startupService,
        IElevationService elevationService,
        ILogService logService,
        bool startMinimized)
    {
        _settingsProvider = settingsProvider;
        _monitorService = monitorService;
        _discordService = discordService;
        _startupService = startupService;
        _elevationService = elevationService;
        _logService = logService;

        // ── свойства формы ────────────────────────────────────────────────────
        Text = "Discord AFK Mute";
        ClientSize = new Size(440, 620);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        // ── иконка в трее ─────────────────────────────────────────────────────
        _trayMenu = new ContextMenuStrip();
        _trayMenu.Items.Add("Открыть", null, (_, _) => ShowForm());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("Заглушить", null, (_, _) => ManualMute());
        _trayMenu.Items.Add("Включить", null, (_, _) => ManualUnmute());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("Выход", null, (_, _) => ExitApplication());

        _trayIcon = new NotifyIcon
        {
            Text = "Discord AFK Mute",
            Icon = SystemIcons.Application,
            ContextMenuStrip = _trayMenu,
            Visible = true,
        };
        _trayIcon.DoubleClick += (_, _) => ShowForm();

        // ── построение интерфейса ─────────────────────────────────────────────
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            RowCount = 24,
            ColumnCount = 2,
            AutoSize = true,
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));

        int row = 0;

        // Заголовок
        var lblTitle = new Label
        {
            Text = "Discord AFK Mute",
            Font = new Font(Font.FontFamily, 13, FontStyle.Bold),
            AutoSize = true,
        };
        panel.Controls.Add(lblTitle, 0, row);
        panel.SetColumnSpan(lblTitle, 2);
        row++;

        // Переключатель мониторинга
        _chkMonitoring = new CheckBox { Text = "Отслеживание включено", AutoSize = true };
        panel.Controls.Add(_chkMonitoring, 0, row);
        panel.SetColumnSpan(_chkMonitoring, 2);
        row++;

        AddSeparator(panel, row++);

        // Время до AFK
        panel.Controls.Add(MakeLabel("Время до AFK:"), 0, row);
        _nudAfkTimeout = new NumericUpDown
        {
            Minimum = 1, Maximum = 120, Value = 3, Width = 70,
        };
        panel.Controls.Add(_nudAfkTimeout, 1, row);
        row++;

        panel.Controls.Add(MakeLabel("(минут)"), 1, row++);

        // Частота проверки
        panel.Controls.Add(MakeLabel("Частота проверки:"), 0, row);
        _nudPollingInterval = new NumericUpDown
        {
            Minimum = 1, Maximum = 30, Value = 1, Width = 70,
        };
        panel.Controls.Add(_nudPollingInterval, 1, row);
        row++;

        panel.Controls.Add(MakeLabel("(секунд)"), 1, row++);

        AddSeparator(panel, row++);

        // Горячая клавиша переключения микрофона
        panel.Controls.Add(MakeLabel("Горячая клавиша:"), 0, row);
        _txtHotkey = new TextBox
        {
            ReadOnly = true,
            Width = 140,
            TextAlign = HorizontalAlignment.Center,
        };
        panel.Controls.Add(_txtHotkey, 1, row);
        row++;

        var lblHotkeyHint = new Label
        {
            Text = "Задайте это же сочетание в Discord: Настройки → Горячие клавиши → "
                 + "«Отключить микрофон». Без глобальной горячей клавиши в Discord "
                 + "переключение работать не будет. Кликните по полю и нажмите нужные клавиши.",
            AutoSize = true,
            MaximumSize = new Size(390, 0),
            ForeColor = Color.DimGray,
            Font = new Font(Font.FontFamily, 8),
        };
        panel.Controls.Add(lblHotkeyHint, 0, row);
        panel.SetColumnSpan(lblHotkeyHint, 2);
        row++;

        AddSeparator(panel, row++);

        // Флажки
        _chkAutoUnmute = new CheckBox
        {
            Text = "Включать микрофон после возвращения",
            AutoSize = true,
        };
        panel.Controls.Add(_chkAutoUnmute, 0, row);
        panel.SetColumnSpan(_chkAutoUnmute, 2);
        row++;

        _chkStartWithWindows = new CheckBox { Text = "Запускать вместе с Windows", AutoSize = true };
        panel.Controls.Add(_chkStartWithWindows, 0, row);
        panel.SetColumnSpan(_chkStartWithWindows, 2);
        row++;

        _chkStartMinimized = new CheckBox { Text = "Запускать свёрнутым", AutoSize = true };
        panel.Controls.Add(_chkStartMinimized, 0, row);
        panel.SetColumnSpan(_chkStartMinimized, 2);
        row++;

        _chkRunAsAdmin = new CheckBox
        {
            Text = "Запускать от имени администратора",
            AutoSize = true,
        };
        panel.Controls.Add(_chkRunAsAdmin, 0, row);
        panel.SetColumnSpan(_chkRunAsAdmin, 2);
        row++;

        AddSeparator(panel, row++);

        // Кнопки
        var btnPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
        };
        _btnSave = new Button { Text = "Сохранить", Width = 100 };
        _btnCheckDiscord = new Button { Text = "Проверить Discord", Width = 130 };
        _btnMute = new Button { Text = "Заглушить", Width = 100 };
        _btnUnmute = new Button { Text = "Включить", Width = 100 };
        btnPanel.Controls.AddRange([_btnSave, _btnCheckDiscord, _btnMute, _btnUnmute]);
        panel.Controls.Add(btnPanel, 0, row);
        panel.SetColumnSpan(btnPanel, 2);
        row++;

        AddSeparator(panel, row++);

        // Статус: права приложения
        panel.Controls.Add(MakeLabel("Права приложения:"), 0, row);
        _lblAppRightsValue = MakeLabel("—");
        panel.Controls.Add(_lblAppRightsValue, 1, row);
        row++;

        // Статус: доступ к Discord
        panel.Controls.Add(MakeLabel("Доступ к Discord:"), 0, row);
        _lblDiscordAccessValue = MakeLabel("—");
        panel.Controls.Add(_lblDiscordAccessValue, 1, row);
        row++;

        // Статус: микрофон (подпись меняется: реальное / по данным приложения)
        _lblMicCaption = MakeLabel("Микрофон:");
        panel.Controls.Add(_lblMicCaption, 0, row);
        _lblMicStateValue = MakeLabel("—");
        panel.Controls.Add(_lblMicStateValue, 1, row);
        row++;

        // Общая строка статуса
        _lblStatus = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Bottom,
            Height = 40,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(4, 0, 0, 0),
            ForeColor = Color.DimGray,
            Font = new Font(Font.FontFamily, 8),
        };
        panel.Controls.Add(_lblStatus, 0, row);
        panel.SetColumnSpan(_lblStatus, 2);

        Controls.Add(panel);

        // ── подписка на события ───────────────────────────────────────────────
        _btnSave.Click += OnSaveClick;
        _btnCheckDiscord.Click += OnCheckDiscordClick;
        _btnMute.Click += (_, _) => ManualMute();
        _btnUnmute.Click += (_, _) => ManualUnmute();
        _txtHotkey.KeyDown += OnHotkeyKeyDown;
        _txtHotkey.Enter += (_, _) => SetStatus("Нажмите новое сочетание клавиш…");
        _monitorService.AfkStateChanged += OnAfkStateChanged;

        Load += OnFormLoad;
        FormClosing += OnFormClosing;
        Resize += OnResize;

        _micRefreshTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _micRefreshTimer.Tick += (_, _) => UpdateMicStateLabel();

        // ── начальная минимизация ─────────────────────────────────────────────
        if (startMinimized)
        {
            WindowState = FormWindowState.Minimized;
            ShowInTaskbar = false;
        }
    }

    // ── события формы ─────────────────────────────────────────────────────────

    private void OnFormLoad(object? sender, EventArgs e)
    {
        LoadSettingsToUi();
        UpdateAppRightsLabel();
        UpdateDiscordLabel(null);
        UpdateMicStateLabel();
        _micRefreshTimer.Start();
        StartMonitor();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            // Сворачиваем в трей вместо закрытия.
            e.Cancel = true;
            HideToTray();
            return;
        }

        _micRefreshTimer.Stop();
        StopMonitor();
        _trayIcon.Visible = false;
    }

    private void OnResize(object? sender, EventArgs e)
    {
        if (WindowState == FormWindowState.Minimized)
            HideToTray();
    }

    // ── обработчики кнопок ────────────────────────────────────────────────────

    private async void OnSaveClick(object? sender, EventArgs e)
    {
        var settings = ReadSettingsFromUi();
        _settingsProvider.Update(settings);
        await _settingsProvider.SaveAsync();

        // Настройки нормализованы при сохранении — показываем итоговое сочетание.
        _pendingHotkey = _settingsProvider.Current.MuteHotkey.Clone();
        _txtHotkey.Text = FormatHotkey(_pendingHotkey);

        // Перенастраиваем автозапуск с учётом новых настроек.
        var exePath = Environment.ProcessPath ?? string.Empty;
        var result = _startupService.Configure(
            settings.StartWithWindows,
            settings.RunAsAdministrator,
            exePath);

        HandleStartupResult(result, settings);

        SetStatus("Настройки сохранены.");
        _logService.Log("Настройки сохранены.");
    }

    private void OnCheckDiscordClick(object? sender, EventArgs e)
    {
        var result = _discordService.CheckAccess();
        UpdateDiscordLabel(result);

        switch (result.Status)
        {
            case DiscordAccessStatus.AccessDenied:
                MessageBox.Show(
                    result.ErrorMessage
                        ?? "Не удалось отправить Discord нажатие клавиш."
                        + "\n\nЗапустите Discord и Discord AFK Mute с одинаковым уровнем прав.",
                    "Ошибка доступа",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                break;

            case DiscordAccessStatus.NotFound:
                SetStatus("Discord не найден — процесс не запущен.");
                break;

            default:
                SetStatus($"Discord найден. Проверьте, что в Discord задано сочетание {FormatHotkey(_pendingHotkey)}.");
                break;
        }
    }

    /// <summary>Перехватывает нажатие клавиш в поле выбора сочетания.</summary>
    private void OnHotkeyKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        // Модификаторы сами по себе сочетанием не являются.
        if (e.KeyCode is Keys.None or Keys.ControlKey or Keys.ShiftKey or Keys.Menu
                      or Keys.LWin or Keys.RWin)
            return;

        _pendingHotkey = MuteHotkey.Normalize(new MuteHotkey
        {
            VirtualKey = (int)e.KeyCode,
            Ctrl = e.Control,
            Shift = e.Shift,
            Alt = e.Alt,
        });

        _txtHotkey.Text = FormatHotkey(_pendingHotkey);
        SetStatus("Нажмите «Сохранить», чтобы применить сочетание.");
    }

    // ── мониторинг ────────────────────────────────────────────────────────────

    private void StartMonitor()
    {
        _monitorCts = new CancellationTokenSource();
        _monitorTask = _monitorService.StartAsync(_monitorCts.Token);
    }

    private void StopMonitor()
    {
        _monitorCts.Cancel();
        try { _monitorTask.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
    }

    private void OnAfkStateChanged(object? sender, AfkStateChangedEventArgs e)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => OnAfkStateChanged(sender, e));
            return;
        }

        SetStatus(e.IsAfk
            ? $"AFK — простой {e.IdleTime:mm\\:ss}. Микрофон отключён."
            : "Вернулся — микрофон включён.");

        UpdateMicStateLabel();
    }

    // ── ручное управление микрофоном ──────────────────────────────────────────

    private void ManualMute() => SendManualCommand(muted: true);

    private void ManualUnmute() => SendManualCommand(muted: false);

    /// <summary>
    /// Кнопки задают целевое состояние, а не переключают «вслепую».
    /// Если реальное/предполагаемое состояние уже совпадает — горячая клавиша не отправляется.
    /// </summary>
    private void SendManualCommand(bool muted)
    {
        DiscordVoiceUiSnapshot voice = _discordService.ProbeVoiceUi();
        if (voice.Presence == DiscordVoicePresence.NotInVoiceChannel)
        {
            UpdateMicStateLabel();
            SetStatus("Нет голосового канала — переключать микрофон нечего.");
            return;
        }

        bool already = (voice.MicrophoneMuted ?? _discordService.AssumedMicrophoneMuted) == muted;

        var result = _discordService.SetMicrophoneMuted(muted);
        UpdateMicStateLabel();

        if (result == MuteOperationResult.Success && already)
        {
            SetStatus(muted
                ? "Микрофон уже отключён."
                : "Микрофон уже включён.");
            return;
        }

        SetStatus(result switch
        {
            MuteOperationResult.Success when muted => "Микрофон отключён.",
            MuteOperationResult.Success => "Микрофон включён.",
            MuteOperationResult.DiscordNotFound => "Discord не найден — процесс не запущен.",
            MuteOperationResult.AccessDenied =>
                "Discord запущен с правами администратора — нажатия клавиш до него не доходят.",
            _ => "Не удалось переключить микрофон.",
        });
    }

    // ── настройки ↔ интерфейс ─────────────────────────────────────────────────

    private void LoadSettingsToUi()
    {
        var s = _settingsProvider.Current;
        _chkMonitoring.Checked = s.MonitoringEnabled;
        _nudAfkTimeout.Value = s.AfkTimeoutMinutes;
        _nudPollingInterval.Value = s.AfkPollingIntervalSeconds;
        _chkAutoUnmute.Checked = s.AutoUnmuteOnReturn;
        _chkStartWithWindows.Checked = s.StartWithWindows;
        _chkStartMinimized.Checked = s.StartMinimized;
        _chkRunAsAdmin.Checked = s.RunAsAdministrator;

        _pendingHotkey = s.MuteHotkey.Clone();
        _txtHotkey.Text = FormatHotkey(_pendingHotkey);
    }

    private AppSettings ReadSettingsFromUi() => new()
    {
        MonitoringEnabled = _chkMonitoring.Checked,
        AfkTimeoutMinutes = (int)_nudAfkTimeout.Value,
        AfkPollingIntervalSeconds = (int)_nudPollingInterval.Value,
        AutoUnmuteOnReturn = _chkAutoUnmute.Checked,
        StartWithWindows = _chkStartWithWindows.Checked,
        StartMinimized = _chkStartMinimized.Checked,
        RunAsAdministrator = _chkRunAsAdmin.Checked,
        MuteHotkey = _pendingHotkey.Clone(),
    };

    private static string FormatHotkey(MuteHotkey hotkey)
    {
        var parts = new List<string>(4);
        if (hotkey.Ctrl) parts.Add("Ctrl");
        if (hotkey.Shift) parts.Add("Shift");
        if (hotkey.Alt) parts.Add("Alt");
        parts.Add(((Keys)hotkey.VirtualKey).ToString());
        return string.Join("+", parts);
    }

    // ── обратная связь по настройке автозапуска ───────────────────────────────

    private void HandleStartupResult(StartupConfigResult result, AppSettings settings)
    {
        if (result == StartupConfigResult.Success)
            return;

        if (result == StartupConfigResult.NeedsElevation)
        {
            var answer = MessageBox.Show(
                "Для создания задачи планировщика с повышенными правами требуются права\n"
              + "администратора, но приложение запущено без них.\n\n"
              + "Перезапустить с правами администратора?",
                "Требуются права администратора",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (answer == DialogResult.Yes)
            {
                bool started = _elevationService.RestartAsAdministrator();
                if (started)
                    ExitApplication();
                else
                    SetStatus("Перезапуск отменён пользователем.");
            }
            else
            {
                // Откатываем флаг, чтобы пользователь не оказался в тупике.
                settings.RunAsAdministrator = false;
                _chkRunAsAdmin.Checked = false;
                _settingsProvider.Update(settings);
                _ = _settingsProvider.SaveAsync();
                SetStatus("Задача планировщика не создана — права не получены.");
            }
        }
        else
        {
            SetStatus("Ошибка настройки автозапуска.");
        }
    }

    // ── метки статуса ─────────────────────────────────────────────────────────

    private void UpdateAppRightsLabel()
    {
        bool isAdmin = _elevationService.IsRunningAsAdministrator();
        _lblAppRightsValue.Text = isAdmin ? "Администратор" : "Обычные";
        _lblAppRightsValue.ForeColor = isAdmin ? Color.DarkGreen : Color.DimGray;
    }

    private void UpdateDiscordLabel(DiscordCheckResult? result)
    {
        if (result is null)
        {
            _lblDiscordAccessValue.Text = "—";
            _lblDiscordAccessValue.ForeColor = Color.DimGray;
            return;
        }

        switch (result.Status)
        {
            case DiscordAccessStatus.Available:
                _lblDiscordAccessValue.Text = "Доступен";
                _lblDiscordAccessValue.ForeColor = Color.DarkGreen;
                break;
            case DiscordAccessStatus.NotFound:
                _lblDiscordAccessValue.Text = "Discord не найден";
                _lblDiscordAccessValue.ForeColor = Color.DimGray;
                break;
            case DiscordAccessStatus.AccessDenied:
                _lblDiscordAccessValue.Text = "Нет доступа";
                _lblDiscordAccessValue.ForeColor = Color.DarkRed;
                break;
        }
    }

    private void UpdateMicStateLabel()
    {
        if (InvokeRequired) { BeginInvoke(UpdateMicStateLabel); return; }

        // UI Automation не должна блокировать поток UI.
        _ = RefreshMicStateAsync();
    }

    private async Task RefreshMicStateAsync()
    {
        DiscordVoiceUiSnapshot snapshot;
        bool assumed;

        try
        {
            snapshot = await Task.Run(() => _discordService.ProbeVoiceUi())
                .ConfigureAwait(true);
            assumed = _discordService.AssumedMicrophoneMuted;
        }
        catch
        {
            return;
        }

        if (IsDisposed)
            return;

        // Вне голоса опрашиваем реже — только ждём подключения к каналу.
        _micRefreshTimer.Interval = snapshot.Presence is DiscordVoicePresence.NotInVoiceChannel
                                                       or DiscordVoicePresence.DiscordNotFound
            ? 5000
            : 2000;

        switch (snapshot.Presence)
        {
            case DiscordVoicePresence.NotInVoiceChannel:
                _lblMicCaption.Text = "Микрофон:";
                _lblMicStateValue.Text = "Нет голосового канала";
                _lblMicStateValue.ForeColor = Color.DimGray;
                return;

            case DiscordVoicePresence.DiscordNotFound:
                _lblMicCaption.Text = "Микрофон:";
                _lblMicStateValue.Text = "Discord не найден";
                _lblMicStateValue.ForeColor = Color.DimGray;
                return;
        }

        bool? actual = snapshot.MicrophoneMuted;
        bool muted = actual ?? assumed;

        _lblMicCaption.Text = actual.HasValue
            ? "Микрофон:"
            : "Микрофон (по данным приложения):";

        _lblMicStateValue.Text = muted ? "Отключён" : "Включён";
        _lblMicStateValue.ForeColor = muted ? Color.DarkRed : Color.DarkGreen;
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired) { BeginInvoke(() => SetStatus(text)); return; }
        _lblStatus.Text = text;
        _trayIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    // ── трей ──────────────────────────────────────────────────────────────────

    private void ShowForm()
    {
        Show();
        WindowState = FormWindowState.Normal;
        ShowInTaskbar = true;
        Activate();
    }

    private void HideToTray()
    {
        Hide();
        ShowInTaskbar = false;
    }

    private void ExitApplication()
    {
        _micRefreshTimer.Stop();
        StopMonitor();
        _trayIcon.Visible = false;
        Application.Exit();
    }

    // ── вспомогательные методы UI ─────────────────────────────────────────────

    private static Label MakeLabel(string text) =>
        new() { Text = text, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft };

    private static void AddSeparator(TableLayoutPanel panel, int row)
    {
        var sep = new Label
        {
            BorderStyle = BorderStyle.Fixed3D,
            Height = 2,
            Dock = DockStyle.Fill,
        };
        panel.Controls.Add(sep, 0, row);
        panel.SetColumnSpan(sep, 2);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _micRefreshTimer.Dispose();
            _monitorCts.Dispose();
            _trayIcon.Dispose();
            _trayMenu.Dispose();
        }
        base.Dispose(disposing);
    }
}
