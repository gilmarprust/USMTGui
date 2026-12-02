using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using UsmtGui.Application.Workspace;
using UsmtGui.Domain.Options;

namespace UsmtGui.Wpf.ViewModels.Options;

/// <summary>Versão editável de <see cref="CommonOptions"/> (os records do domínio são imutáveis).</summary>
public sealed partial class CommonOptionsEditor : ObservableObject
{
    private bool _loading;

    public event EventHandler? Changed;

    public ObservableCollection<SelectableItem> XmlFiles { get; } = [];

    public ObservableCollection<string> ConfigChoices { get; } = [];

    [ObservableProperty] private string _configFile = OptionChoices.NoConfigFile;
    [ObservableProperty] private VerbosityLevel _verbosity = VerbosityLevel.All;
    [ObservableProperty] private bool _continueOnError = true;
    [ObservableProperty] private string _retryCount = string.Empty;
    [ObservableProperty] private string _retryWaitSeconds = string.Empty;
    [ObservableProperty] private StoreType _storeType;
    [ObservableProperty] private bool _encryptionEnabled;
    [ObservableProperty] private string _encryptionStrength = string.Empty;
    [ObservableProperty] private bool _useKeyFile;
    [ObservableProperty] private string _encryptionKey = string.Empty;
    [ObservableProperty] private string _encryptionKeyFile = string.Empty;
    [ObservableProperty] private UserSelectionMode _userMode;
    [ObservableProperty] private bool _useSidInCommand = true;
    [ObservableProperty] private string _excludedAccounts = string.Empty;
    [ObservableProperty] private string _lastLogonDays = string.Empty;
    [ObservableProperty] private bool _writeProgressLog = true;
    [ObservableProperty] private string _additionalArguments = string.Empty;

    public bool IsLastLogon => UserMode == UserSelectionMode.LastLogon;

    public bool IsSelectedUsers => UserMode == UserSelectionMode.Selected;

    public void Load(CommonOptions options, IReadOnlyList<XmlFileInfo> available)
    {
        _loading = true;
        try
        {
            foreach (var item in XmlFiles) item.PropertyChanged -= OnItemChanged;
            XmlFiles.Clear();

            // Primeiro os XMLs do preset, na ordem do preset (a ordem do /i é mantida).
            foreach (var file in options.MigrationXmlFiles)
            {
                var info = available.FirstOrDefault(a => string.Equals(a.Name, file, StringComparison.OrdinalIgnoreCase));
                AddXml(file, info is null ? "Não encontrado" : XmlFileClassifier.Label(info.Kind), info is null ? "Ausente" : XmlFileClassifier.Label(info.Kind), selected: true);
            }

            foreach (var info in available.Where(a => a.Kind != XmlFileKind.Config))
            {
                if (XmlFiles.Any(x => string.Equals(x.Name, info.Name, StringComparison.OrdinalIgnoreCase))) continue;
                AddXml(info.Name, XmlFileClassifier.Label(info.Kind), XmlFileClassifier.Label(info.Kind), selected: false);
            }

            ConfigChoices.Clear();
            ConfigChoices.Add(OptionChoices.NoConfigFile);
            foreach (var info in available.Where(a => a.Kind == XmlFileKind.Config)) ConfigChoices.Add(info.Name);
            if (!string.IsNullOrWhiteSpace(options.ConfigFile) && !ConfigChoices.Contains(options.ConfigFile)) ConfigChoices.Add(options.ConfigFile);
            ConfigFile = string.IsNullOrWhiteSpace(options.ConfigFile) ? OptionChoices.NoConfigFile : options.ConfigFile;

            Verbosity = options.Verbosity;
            ContinueOnError = options.ContinueOnError;
            RetryCount = options.RetryCount?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            RetryWaitSeconds = options.RetryWaitSeconds?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            StoreType = options.StoreType;
            EncryptionEnabled = options.Encryption.Enabled;
            EncryptionStrength = options.Encryption.Strength ?? string.Empty;
            UseKeyFile = !string.IsNullOrEmpty(options.Encryption.KeyFile);
            EncryptionKey = options.Encryption.Key ?? string.Empty;
            EncryptionKeyFile = options.Encryption.KeyFile ?? string.Empty;
            UserMode = options.Users.Mode;
            UseSidInCommand = options.Users.UseSidInCommand;
            ExcludedAccounts = string.Join(Environment.NewLine, options.Users.ExcludedAccounts);
            LastLogonDays = options.Users.LastLogonDays?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            WriteProgressLog = options.WriteProgressLog;
            AdditionalArguments = options.AdditionalArguments ?? string.Empty;
        }
        finally
        {
            _loading = false;
        }

        UpdateExclusiveXml();
    }

    /// <summary>Monta o record. Os SIDs escolhidos não fazem parte do preset (são escolhidos na hora).</summary>
    public CommonOptions ToOptions(CommonOptions original) => original with
    {
        MigrationXmlFiles = XmlFiles.Where(x => x.IsSelected).Select(x => x.Name).ToList(),
        ConfigFile = ConfigFile == OptionChoices.NoConfigFile ? null : ConfigFile,
        Verbosity = Verbosity,
        ContinueOnError = ContinueOnError,
        RetryCount = ParseInt(RetryCount),
        RetryWaitSeconds = ParseInt(RetryWaitSeconds),
        StoreType = StoreType,
        Encryption = new EncryptionOptions
        {
            Enabled = EncryptionEnabled,
            Strength = string.IsNullOrWhiteSpace(EncryptionStrength) ? null : EncryptionStrength,
            Key = EncryptionEnabled && !UseKeyFile && EncryptionKey.Length > 0 ? EncryptionKey : null,
            KeyFile = EncryptionEnabled && UseKeyFile && EncryptionKeyFile.Length > 0 ? EncryptionKeyFile : null,
        },
        Users = original.Users with
        {
            Mode = UserMode,
            UseSidInCommand = UseSidInCommand,
            ExcludedAccounts = ExcludedAccounts
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList(),
            LastLogonDays = UserMode == UserSelectionMode.LastLogon ? ParseInt(LastLogonDays) : null,
            LastLogonSince = null,
        },
        WriteProgressLog = WriteProgressLog,
        AdditionalArguments = string.IsNullOrWhiteSpace(AdditionalArguments) ? null : AdditionalArguments.Trim(),
    };

    public void MoveXml(SelectableItem item, int delta)
    {
        var index = XmlFiles.IndexOf(item);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= XmlFiles.Count) return;
        XmlFiles.Move(index, target);
        RaiseChanged();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(UserMode))
        {
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(IsLastLogon)));
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(IsSelectedUsers)));
        }

        RaiseChanged();
    }

    private void AddXml(string name, string detail, string badge, bool selected)
    {
        var item = new SelectableItem(name, detail) { IsSelected = selected, Badge = badge };
        item.PropertyChanged += OnItemChanged;
        XmlFiles.Add(item);
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SelectableItem.IsSelected)) return;
        UpdateExclusiveXml();
        RaiseChanged();
    }

    /// <summary>MigDocs.xml e MigUser.xml não podem ser usados juntos: marcar um bloqueia o outro.</summary>
    private void UpdateExclusiveXml()
    {
        var docs = Find(Application.Validation.OptionsValidator.MigDocs);
        var user = Find(Application.Validation.OptionsValidator.MigUser);
        if (docs is null || user is null) return;

        // Se os dois vierem marcados de um preset antigo, ficam liberados para o técnico desmarcar um.
        docs.IsEnabled = !user.IsSelected || docs.IsSelected;
        user.IsEnabled = !docs.IsSelected || user.IsSelected;
    }

    private SelectableItem? Find(string name) =>
        XmlFiles.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

    private void RaiseChanged()
    {
        if (!_loading) Changed?.Invoke(this, EventArgs.Empty);
    }


    private static int? ParseInt(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
}
