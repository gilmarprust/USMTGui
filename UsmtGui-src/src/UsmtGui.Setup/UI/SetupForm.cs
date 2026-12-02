using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using UsmtGui.Setup.Components;

namespace UsmtGui.Setup.UI;

/// <summary>Janela do assistente: mostra o que falta na pasta portable e baixa/copia cada item para o lugar certo.</summary>
internal sealed class SetupForm : Form, ISetupReporter
{
    private readonly SetupContext _context;

    private readonly Label _runtimeStatus = StatusLabel();
    private readonly Label _usmtStatus = StatusLabel();
    private readonly Label _cmTraceStatus = StatusLabel();

    private readonly Button _runtimeDownload = Theme.MakeButton("Baixar");
    private readonly Button _usmtDownload = Theme.MakeButton("Baixar do ADK");
    private readonly Button _usmtFolder = Theme.MakeButton("Copiar de uma pasta…");
    private readonly Button _cmTraceFind = Theme.MakeButton("Copiar deste PC");
    private readonly Button _cmTraceFile = Theme.MakeButton("Escolher arquivo…");
    private readonly CheckBox _removeAdk = new()
    {
        Text = "Remover o ADK do Windows depois de copiar o USMT",
        Checked = true,
        AutoSize = true,
        ForeColor = Theme.Muted,
        Margin = new Padding(0, 6, 0, 0),
    };

    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Height = 8, Style = ProgressBarStyle.Continuous };
    private readonly Label _progressText = new() { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 4, 0, 0) };
    private readonly TextBox _log = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        BackColor = Color.FromArgb(0x16, 0x18, 0x1B),
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle,
        Font = Theme.Mono,
    };

    private readonly Button _all = Theme.MakeButton("Baixar tudo que falta", primary: true);
    private readonly Button _open = Theme.MakeButton("Abrir USMT Gui");
    private readonly Button _close = Theme.MakeButton("Fechar");

    private CancellationTokenSource? _cts;

    public SetupForm(SetupContext context)
    {
        _context = context;

        Text = "USMT Gui - Preparar a pasta";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(860, 640);
        MinimumSize = new Size(720, 560);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;

        BuildLayout();
        WireEvents();
        RefreshStatus();
        Log($"Pasta: {_context.BaseDirectory}");
        Log($"Arquitetura do Windows: {_context.Architecture}");
    }

    // ---------- Layout ----------

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            Padding = new Padding(20, 16, 20, 16),
            BackColor = Theme.Background,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        root.Controls.Add(new Label { Text = "Preparar a pasta do USMT Gui", Font = Theme.Title, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
        root.Controls.Add(new Label
        {
            Text = "O USMT Gui precisa do .NET Desktop Runtime na pasta runtime\\ e dos binários do USMT (Windows ADK) em shared\\. " +
                   "Os arquivos vêm das fontes oficiais da Microsoft e têm a assinatura ou o hash conferidos antes de serem usados.",
            AutoSize = true,
            MaximumSize = new Size(800, 0),
            ForeColor = Theme.Muted,
            Margin = new Padding(0, 0, 0, 12),
        });

        root.Controls.Add(Card($".NET {_context.Settings.DotnetVersion} Desktop Runtime (binários x64, sem instalador)", "runtime\\", _runtimeStatus, null, _runtimeDownload));
        root.Controls.Add(Card("User State Migration Tool (Windows ADK)", $"shared\\{_context.Architecture}\\", _usmtStatus, _removeAdk, _usmtDownload, _usmtFolder));
        root.Controls.Add(Card("CMTrace (opcional)", "shared\\CMTrace.exe", _cmTraceStatus, null, _cmTraceFind, _cmTraceFile));

        var links = new LinkLabel
        {
            Text = "Download manual: Windows ADK  ·  Binários do .NET Desktop Runtime  ·  Abrir a pasta",
            AutoSize = true,
            LinkColor = Theme.AccentHover,
            ActiveLinkColor = Theme.Text,
            ForeColor = Theme.Muted,
            Margin = new Padding(0, 6, 0, 10),
        };
        AddLink(links, "Windows ADK", _context.Settings.AdkPageUrl);
        AddLink(links, "Binários do .NET Desktop Runtime", _context.Settings.DotnetPageUrl);
        AddLink(links, "Abrir a pasta", _context.BaseDirectory);
        links.LinkClicked += (_, e) => OpenUrl((string)e.Link.LinkData);
        root.Controls.Add(links);

        root.Controls.Add(_progress);
        root.Controls.Add(_progressText);

        root.Controls.Add(_log);

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            Margin = new Padding(0, 12, 0, 0),
            WrapContents = false,
        };
        bottom.Controls.Add(_close);
        bottom.Controls.Add(_open);
        bottom.Controls.Add(_all);
        root.Controls.Add(bottom);

        for (var i = 0; i < root.Controls.Count; i++)
            root.RowStyles.Add(root.Controls[i] == _log ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        root.RowCount = root.Controls.Count;

        Controls.Add(root);
    }

    private static Panel Card(string title, string path, Label status, Control? extra, params Button[] buttons)
    {
        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = Theme.Surface,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 8),
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill, Margin = Padding.Empty };
        left.Controls.Add(new Label { Text = $"{title}   ", Font = Theme.Bold, AutoSize = true, Margin = Padding.Empty });
        left.Controls.Add(new Label { Text = path, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
        left.Controls.Add(status);
        if (extra != null) left.Controls.Add(extra);

        var right = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        right.Controls.AddRange(buttons);

        card.Controls.Add(left, 0, 0);
        card.Controls.Add(right, 1, 0);
        return card;
    }

    private static Label StatusLabel() => new() { AutoSize = true, MaximumSize = new Size(520, 0), Margin = Padding.Empty };

    private static void AddLink(LinkLabel label, string text, string target)
    {
        var start = label.Text.IndexOf(text, StringComparison.Ordinal);
        if (start >= 0) label.Links.Add(start, text.Length, target);
    }

    // ---------- Ações ----------

    private void WireEvents()
    {
        _runtimeDownload.Click += async (_, _) => await RunAsync("Baixar os binários do .NET Desktop Runtime", ct => _context.Runtime.InstallAsync(this, ct));
        _usmtDownload.Click += async (_, _) => await RunAsync("Obter o USMT do Windows ADK", ct => _context.Usmt.InstallFromAdkAsync(_removeAdk.Checked, this, ct));
        _usmtFolder.Click += async (_, _) => await CopyUsmtFromFolderAsync();
        _cmTraceFind.Click += async (_, _) => await CopyCmTraceFromPcAsync();
        _cmTraceFile.Click += async (_, _) => await CopyCmTraceFromFileAsync();
        _all.Click += async (_, _) => await InstallAllAsync();
        _open.Click += (_, _) => OpenMain();
        _close.Click += (_, _) =>
        {
            if (_cts != null) _cts.Cancel();
            else Close();
        };
        FormClosing += (_, e) =>
        {
            if (_cts == null) return;
            if (MessageBox.Show(this, "Uma operação está em andamento. Cancelar e fechar?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                _cts.Cancel();
            else
                e.Cancel = true;
        };
    }

    private async Task InstallAllAsync()
    {
        await RunAsync("Baixar tudo que falta", async ct =>
        {
            if (!_context.Runtime.IsInPortableFolder)
                await _context.Runtime.InstallAsync(this, ct);

            if (!_context.Usmt.GetStatus().IsOk)
                await _context.Usmt.InstallFromAdkAsync(_removeAdk.Checked, this, ct);

            if (_context.CmTrace.GetStatus().Level != StatusLevel.Ok)
            {
                var local = _context.CmTrace.FindOnThisPc();
                if (local != null) await _context.CmTrace.CopyFromAsync(local, this);
                else if (_context.CmTrace.CanDownload) await _context.CmTrace.DownloadAsync(this, ct);
                else Log("CMTrace: não há cópia neste PC. Ele é opcional; veja o README para obter o CMTrace.exe.");
            }
        });

        if (_context.ReadyToLaunch &&
            MessageBox.Show(this, "Tudo pronto. Abrir o USMT Gui agora?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            OpenMain();
        }
    }

    private async Task CopyUsmtFromFolderAsync()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = $"Escolha a pasta {_context.Architecture} do USMT (a que tem scanstate.exe e loadstate.exe).",
            ShowNewFolderButton = false,
        };
        var adk = _context.Usmt.FindInstalledAdk();
        if (adk != null) dialog.SelectedPath = adk;
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        if (_context.Usmt.ResolveSourceFolder(dialog.SelectedPath) == null)
        {
            MessageBox.Show(this, $"scanstate.exe não foi encontrado em:\n{dialog.SelectedPath}\n\nEscolha a pasta {_context.Architecture} do User State Migration Tool.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        await RunAsync("Copiar o USMT", ct => _context.Usmt.CopyFromAsync(dialog.SelectedPath, this, ct));
    }

    private async Task CopyCmTraceFromPcAsync()
    {
        var local = _context.CmTrace.FindOnThisPc();
        if (local != null)
        {
            await RunAsync("Copiar o CMTrace", _ => _context.CmTrace.CopyFromAsync(local, this));
            return;
        }

        if (_context.CmTrace.CanDownload)
        {
            await RunAsync("Baixar o CMTrace", ct => _context.CmTrace.DownloadAsync(this, ct));
            return;
        }

        MessageBox.Show(this,
            "O CMTrace.exe não foi encontrado neste PC (C:\\Windows\\CCM).\n\n" +
            "A Microsoft não publica o CMTrace avulso. Ele vem com o Configuration Manager: no cliente (C:\\Windows\\CCM\\CMTrace.exe) " +
            "ou na mídia de instalação (SMSSETUP\\TOOLS\\CMTrace.exe). Use \"Escolher arquivo…\" para copiar de outro lugar.\n\n" +
            "Ele é opcional: o USMT Gui mostra o log mesmo sem ele.",
            Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task CopyCmTraceFromFileAsync()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Escolha o CMTrace.exe",
            Filter = "CMTrace.exe|CMTrace.exe|Executáveis (*.exe)|*.exe",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        await RunAsync("Copiar o CMTrace", _ => _context.CmTrace.CopyFromAsync(dialog.FileName, this));
    }

    private void OpenMain()
    {
        if (_context.TryLaunchMain(out var error))
        {
            _cts?.Cancel();
            _cts = null;
            Close();
            return;
        }

        MessageBox.Show(this, $"Não foi possível abrir o USMT Gui.\n\n{error}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private async Task RunAsync(string title, Func<CancellationToken, Task> operation)
    {
        if (_cts != null) return;

        _cts = new CancellationTokenSource();
        SetBusy(true);
        Log($"— {title} —");
        try
        {
            await operation(_cts.Token);
            Log($"{title}: concluído.");
        }
        catch (OperationCanceledException)
        {
            Log($"{title}: cancelado.");
        }
        catch (Exception ex)
        {
            var message = ex is AggregateException agg && agg.InnerException != null ? agg.InnerException.Message : ex.Message;
            Log($"ERRO: {message}");
            if (!IsDisposed)
                MessageBox.Show(this, $"{title} falhou.\n\n{message}\n\nSe não houver internet ou o download estiver bloqueado, use os links de download manual " +
                                      "ou \"Copiar de uma pasta…\".", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            if (!IsDisposed)
            {
                SetBusy(false);
                RefreshStatus();
            }
        }
    }

    private void SetBusy(bool busy)
    {
        foreach (var button in new[] { _runtimeDownload, _usmtDownload, _usmtFolder, _cmTraceFind, _cmTraceFile, _all, _open })
            button.Enabled = !busy;
        _removeAdk.Enabled = !busy;
        _close.Text = busy ? "Cancelar" : "Fechar";

        if (busy) return;
        _progress.Style = ProgressBarStyle.Continuous;
        _progress.Value = 0;
        _progressText.Text = string.Empty;
    }

    private void RefreshStatus()
    {
        Show(_runtimeStatus, _context.Runtime.GetStatus());
        Show(_usmtStatus, _context.Usmt.GetStatus());
        Show(_cmTraceStatus, _context.CmTrace.GetStatus());

        _runtimeDownload.Text = _context.Runtime.IsInPortableFolder ? "Atualizar" : "Baixar";
        _usmtDownload.Text = _context.Usmt.FindInstalledAdk() != null ? "Copiar do ADK instalado" : "Baixar do ADK";
        _open.Enabled = _cts == null && _context.ReadyToLaunch;

        if (!_context.MainExeFound)
            _progressText.Text = $"{SetupContext.MainExeName} não encontrado em runtime\\. Copie o UsmtGui.App.exe da versão (Releases) para {_context.MainExe}.";
    }

    private static void Show(Label label, ComponentStatus status)
    {
        label.Text = (status.Level == StatusLevel.Ok ? "✔  " : status.Level == StatusLevel.Warning ? "●  " : "✖  ") + status.Text;
        label.ForeColor = Theme.For(status.Level);
    }

    private static void OpenUrl(string target)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Sem navegador associado: o endereço também está no README.
        }
    }

    // ---------- ISetupReporter (chamado de qualquer thread) ----------

    public void Log(string message) => OnUi(() =>
    {
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    });

    public void Progress(int? percent, string text) => OnUi(() =>
    {
        if (percent is { } value)
        {
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = Math.Max(0, Math.Min(100, value));
        }
        else
        {
            _progress.Style = ProgressBarStyle.Marquee;
        }

        _progressText.Text = text;
    });

    private void OnUi(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired && IsHandleCreated) BeginInvoke(action);
        else if (!InvokeRequired) action();
    }
}
