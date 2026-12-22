using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Nitrox.Launcher.Models;
using Nitrox.Launcher.Models.Design;
using Nitrox.Launcher.Models.Services;
using Nitrox.Launcher.Models.Utils;
using Nitrox.Launcher.Models.Validators;
using Nitrox.Launcher.ViewModels.Abstract;
using Nitrox.Model.Configuration;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.Helper;
using Nitrox.Model.Logger;
using Nitrox.Model.Serialization;
using Config = Nitrox.Model.Configuration.SubnauticaServerOptions;

namespace Nitrox.Launcher.ViewModels;

internal partial class ManageServerViewModel : RoutableViewModelBase, IServerViewModel
{
    private readonly string[] advancedSettingsDeniedFields =
    [
        "password", "filename", nameof(Config.ServerPort), nameof(Config.MaxConnections), nameof(Config.PortForward), nameof(Config.SaveInterval), nameof(Config.Seed), nameof(Config.GameMode), nameof(Config.DisableConsole),
        nameof(Config.LanDiscovery), nameof(Config.DefaultPlayerPerm), nameof(Config.KeepInventoryOnDeath), nameof(Config.PvpEnabled)
    ];

    private readonly DialogService dialogService;
    private readonly IKeyValueStore keyValueStore;
    private readonly ServerService serverService;
    private readonly StorageService storageService;

    [ObservableProperty]
    public partial ServerEntry? Server { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial bool ServerAllowCommands { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial bool ServerAllowKeepInventory { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial bool ServerAllowLanDiscovery { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial bool ServerAllowPvP { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial bool ServerAutoPortForward { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    [NotifyDataErrorInfo]
    [Range(10, 86400, ErrorMessage = "Value must be between 10s and 24 hours (86400s).")]
    public partial int ServerAutoSaveInterval { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial Perms ServerDefaultPlayerPerm { get; set; }

    [ObservableProperty]
    public partial bool ServerEmbedded { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial SubnauticaGameMode ServerGameMode { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial Bitmap? ServerIcon { get; set; }
    private string? serverIconDir;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreBackupCommand), nameof(DeleteServerCommand))]
    public partial bool ServerIsOnline { get; set; }

    [ObservableProperty]
    public partial bool ServerIsLoading { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    [Range(1, 1000)]
    [NotifyDataErrorInfo]
    public partial int ServerMaxPlayers { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    [NotifyDataErrorInfo]
    [Required]
    [FileName]
    [NotEndsWith(".")]
    [NitroxUniqueSaveName(nameof(SavesFolderDir), true, nameof(OriginalServerName))]
    public partial string? ServerName { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial string? ServerPassword { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    public partial int ServerPlayerCount { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    [NotifyDataErrorInfo]
    [Range(ushort.MinValue, ushort.MaxValue)]
    public partial int ServerPort { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(BackCommand), nameof(RestoreBackupCommand), nameof(StartServerCommand))]
    [NotifyDataErrorInfo]
    [NitroxWorldSeed]
    public partial string? ServerSeed { get; set; }
    public static Array PlayerPerms => Enum.GetValues(typeof(Perms)).OfType<Perms>().Distinct().ToArray();
    public string? OriginalServerName => Server?.Name;

    private string SaveFolderDirectory => Path.Combine(SavesFolderDir, Server?.Name ?? throw new Exception($"{nameof(Server)} is not set"));
    private string SavesFolderDir => keyValueStore.GetSavesPath();

    public ManageServerViewModel(DialogService dialogService, StorageService storageService, IKeyValueStore keyValueStore, ServerService serverService)
    {
        this.dialogService = dialogService;
        this.storageService = storageService;
        this.keyValueStore = keyValueStore;
        this.serverService = serverService;

        if (!IsDesignMode)
        {
            ServerEmbedded = keyValueStore.GetPreferEmbedded();
        }

        this.RegisterMessageListener<ServerStatusMessage, ManageServerViewModel>((status, vm) =>
        {
            if (vm.Server?.LastProcessId != status.ProcessId)
            {
                return;
            }
            vm.ServerIsOnline = status.IsOnline;
            vm.ServerIsLoading = status.IsLoading;
            vm.ServerPlayerCount = status.PlayerCount;
        });
    }

    [RelayCommand(CanExecute = nameof(CanGoBackAndStartServer))]
    public async Task StartServerAsync()
    {
        if (Server == null)
        {
            throw new InvalidOperationException($"{nameof(Server)} should not be null");
        }
        await serverService.StartServerAsync(Server);
    }

    [RelayCommand]
    public async Task StopServerAsync()
    {
        if (Server == null)
        {
            throw new InvalidOperationException($"{nameof(Server)} should not be null");
        }
        await Server.StopAsync();
    }

    [MemberNotNull(nameof(Server))]
    public async Task RefreshAndLoadFromAsync(ServerEntry entry, string? savePath = null)
    {
        savePath ??= entry.Name != null ? Path.Combine(KeyValueStore.Instance.GetSavesPath(), entry.Name) : null;
        if (savePath != null)
        {
            await entry.RefreshFromDirectoryAsync(savePath);
        }
        Server = entry;
        ServerIsOnline = Server.IsOnline;
        ServerIsLoading = Server.IsLoading;
        ServerName = Server.Name;
        ServerIcon = Server.ServerIcon;
        ServerPassword = Server.Password;
        ServerGameMode = Server.GameMode;
        ServerSeed = Server.Seed;
        ServerDefaultPlayerPerm = Server.PlayerPermissions;
        ServerAutoSaveInterval = Server.AutoSaveInterval;
        ServerMaxPlayers = Server.MaxPlayers;
        ServerPlayerCount = Server.PlayerCount;
        ServerPort = Server.Port;
        ServerAutoPortForward = Server.PortForward;
        ServerAllowLanDiscovery = Server.AllowLanDiscovery;
        ServerAllowCommands = Server.AllowCommands;
        ServerAllowPvP = Server.AllowPvP;
        ServerAllowKeepInventory = Server.AllowKeepInventory;
    }

    private bool HasChanges() => Server != null &&
                                 (ServerName != Server.Name ||
                                  ServerIcon != Server.ServerIcon ||
                                  ServerPassword != Server.Password ||
                                  ServerGameMode != Server.GameMode ||
                                  ServerSeed != Server.Seed ||
                                  ServerDefaultPlayerPerm != Server.PlayerPermissions ||
                                  ServerAutoSaveInterval != Server.AutoSaveInterval ||
                                  ServerMaxPlayers != Server.MaxPlayers ||
                                  ServerPlayerCount != Server.PlayerCount ||
                                  ServerPort != Server.Port ||
                                  ServerAutoPortForward != Server.PortForward ||
                                  ServerAllowLanDiscovery != Server.AllowLanDiscovery ||
                                  ServerAllowCommands != Server.AllowCommands ||
                                  ServerAllowPvP != Server.AllowPvP ||
                                  ServerAllowKeepInventory != Server.AllowKeepInventory);

    [RelayCommand(CanExecute = nameof(CanGoBackAndStartServer))]
    private void Back() => ChangeViewToPrevious<ServersViewModel>();

    private bool CanGoBackAndStartServer() => !HasChanges();

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (Server == null)
        {
            throw new InvalidOperationException($"{nameof(Server)} must not be null");
        }
        if (ServerName == null)
        {
            throw new InvalidOperationException($"{nameof(ServerName)} must not be null");
        }
        if (ServerPassword == null)
        {
            throw new InvalidOperationException($"{nameof(ServerPassword)} must not be null");
        }
        if (ServerSeed == null)
        {
            throw new InvalidOperationException($"{nameof(ServerSeed)} must not be null");
        }

        // If world name was changed, rename save folder to match it
        string newPath = Path.Combine(SavesFolderDir, ServerName);
        if (SaveFolderDirectory != newPath)
        {
            // Windows, by default, ignores case when renaming folders. We circumvent this by changing the name to a random one, and then to the desired name.
            // OS tmp directory is not used because on Linux this causes cross-link error, see https://github.com/dotnet/runtime/issues/31149
            string tempSavePath = Path.Combine(SavesFolderDir, $"{Guid.NewGuid():N}_{ServerName[..Math.Min(ServerName.Length, 10)]}");
            Directory.Move(SaveFolderDirectory, tempSavePath);
            Directory.Move(tempSavePath, newPath);
        }

        // Update the servericon.png file if needed
        if (Server.ServerIcon != ServerIcon && serverIconDir != null)
        {
            File.Copy(serverIconDir, Path.Combine(newPath, "servericon.png"), true);
        }

        Server.Name = ServerName;
        Server.ServerIcon = ServerIcon;
        Server.Password = ServerPassword;
        Server.GameMode = ServerGameMode;
        Server.Seed = ServerSeed;
        Server.PlayerPermissions = ServerDefaultPlayerPerm;
        Server.AutoSaveInterval = ServerAutoSaveInterval;
        Server.MaxPlayers = ServerMaxPlayers;
        Server.PlayerCount = ServerPlayerCount;
        Server.Port = ServerPort;
        Server.PortForward = ServerAutoPortForward;
        Server.AllowLanDiscovery = ServerAllowLanDiscovery;
        Server.AllowCommands = ServerAllowCommands;
        Server.AllowPvP = ServerAllowPvP;
        Server.AllowKeepInventory = ServerAllowKeepInventory;

        Config config = NitroxConfig.Load<Config>(SaveFolderDirectory);
        config.ServerPassword = Server.Password;
        if (Server.IsNewServer) { config.Seed = Server.Seed; }
        config.GameMode = Server.GameMode;
        config.DefaultPlayerPerm = Server.PlayerPermissions;
        config.SaveInterval = (int)TimeSpan.FromSeconds(Server.AutoSaveInterval).TotalMilliseconds;
        config.MaxConnections = (byte)Server.MaxPlayers;
        config.ServerPort = (ushort)Server.Port;
        config.PortForward = Server.PortForward;
        config.LanDiscovery = Server.AllowLanDiscovery;
        config.DisableConsole = !Server.AllowCommands;
        config.PvpEnabled = Server.AllowPvP;
        config.KeepInventoryOnDeath = Server.AllowKeepInventory;
        NitroxConfig.CreateFile(SaveFolderDirectory, config);

        Undo(); // Used to update the UI with corrected values (Trims and ToUppers)

        BackCommand.NotifyCanExecuteChanged();
        StartServerCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        RestoreBackupCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    private bool CanSave() => !HasErrors && !ServerIsOnline && HasChanges();

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (Server == null)
        {
            throw new InvalidOperationException($"{nameof(Server)} must not be null");
        }

        ServerName = Server.Name;
        ServerIcon = Server.ServerIcon;
        ServerPassword = Server.Password;
        ServerGameMode = Server.GameMode;
        ServerSeed = Server.Seed;
        ServerDefaultPlayerPerm = Server.PlayerPermissions;
        ServerAutoSaveInterval = Server.AutoSaveInterval;
        ServerMaxPlayers = Server.MaxPlayers;
        ServerPlayerCount = Server.PlayerCount;
        ServerPort = Server.Port;
        ServerAutoPortForward = Server.PortForward;
        ServerAllowLanDiscovery = Server.AllowLanDiscovery;
        ServerAllowCommands = Server.AllowCommands;
        ServerAllowPvP = Server.AllowPvP;
        ServerAllowKeepInventory = Server.AllowKeepInventory;
    }

    private bool CanUndo() => !ServerIsOnline && HasChanges();

    [RelayCommand]
    private async Task ChangeServerIconAsync()
    {
        try
        {
            IReadOnlyList<IStorageFile> files = await storageService.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select an image",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("All Images + Icons")
                    {
                        Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.bmp", "*.ico"],
                        AppleUniformTypeIdentifiers = ["public.image"],
                        MimeTypes = ["image/*"]
                    }
                ]
            });
            string newIconFile = files.FirstOrDefault()?.TryGetLocalPath();
            if (newIconFile == null || !File.Exists(newIconFile))
            {
                return;
            }

            serverIconDir = newIconFile;
            ServerIcon = new Bitmap(serverIconDir);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }

    [RelayCommand]
    private async Task ShowAdvancedSettings()
    {
        if (Server == null)
        {
            throw new InvalidOperationException($"{nameof(Server)} must not be null");
        }

        ObjectPropertyEditorViewModel result = await dialogService.ShowAsync<ObjectPropertyEditorViewModel>(model =>
        {
            model.Title = $"Server '{ServerName}' config editor";
            model.FieldAcceptFilter = p => !advancedSettingsDeniedFields.Any(v => p.Name.Contains(v, StringComparison.OrdinalIgnoreCase));
            model.OwnerObject = LoadConfig();
            model.DisableButtons = Server.IsOnline;
        });
        if (result && result!.OwnerObject is Config config)
        {
            StoreConfig(config);
        }
        await RefreshAndLoadFromAsync(Server);
    }

    [RelayCommand]
    private void OpenWorldFolder() => OpenPath(SaveFolderDirectory);

    [RelayCommand(CanExecute = nameof(CanRestoreBackup))]
    private async Task RestoreBackup()
    {
        if (Server == null)
        {
            throw new InvalidOperationException($"{nameof(Server)} must not be null");
        }

        BackupRestoreViewModel result = await dialogService.ShowAsync<BackupRestoreViewModel>(model =>
        {
            model.Title = $"Restore a Backup for '{ServerName}'";
            model.SaveFolderDirectory = SaveFolderDirectory;
        });

        if (result)
        {
            string backupFile = result!.SelectedBackup?.BackupFilePath;
            try
            {
                if (!File.Exists(backupFile))
                {
                    throw new FileNotFoundException("Selected backup file not found.", backupFile);
                }

                foreach (string file in Directory.GetFiles(SaveFolderDirectory, "*"))
                {
                    TryDeleteFile(file);
                }
                await ZipFile.ExtractToDirectoryAsync(backupFile, SaveFolderDirectory, true);
                await RefreshAndLoadFromAsync(Server, SaveFolderDirectory);
                LauncherNotifier.Success("Backup restored successfully.");
            }
            catch (Exception ex)
            {
                await dialogService.ShowErrorAsync(ex, "Error while restoring backup");
            }
        }
    }

    private bool CanRestoreBackup() => !ServerIsOnline && !HasChanges();

    [RelayCommand(CanExecute = nameof(CanDeleteServer))]
    private async Task DeleteServerAsync()
    {
        await CoreDeleteServerAsync();
    }

    [RelayCommand(CanExecute = nameof(CanDeleteServer))]
    private async Task ForceDeleteServerAsync()
    {
        await CoreDeleteServerAsync(true);
    }

    private async Task CoreDeleteServerAsync(bool force = false)
    {
        if (ServerName == null)
        {
            throw new InvalidOperationException($"{nameof(ServerName)} must not be null");
        }

        if (!force)
        {
            DialogBoxViewModel modal = await dialogService.ShowAsync<DialogBoxViewModel>(model =>
            {
                model.Title = $"Are you sure you want to delete the server '{ServerName}'?";
                model.ButtonOptions = ButtonOptions.YesNo;
            });
            if (!modal)
            {
                return;
            }
        }

        try
        {
            TryDeleteDirectory(SaveFolderDirectory, true);
            WeakReferenceMessenger.Default.Send(new SaveDeletedMessage(ServerName));
            ChangeViewToPrevious();
        }
        catch (Exception ex)
        {
            await dialogService.ShowErrorAsync(ex, $"Error while deleting world \"{ServerName}\"");
        }
    }

    partial void OnServerEmbeddedChanged(bool value)
    {
        keyValueStore.SetPreferEmbedded(value);
    }

    private bool CanDeleteServer() => !ServerIsOnline;

    private Config LoadConfig() => NitroxConfig.Load<Config>(SaveFolderDirectory);

    private void StoreConfig(Config config)
    {
        NitroxConfig.CreateFile(Path.Combine(SaveFolderDirectory, typeof(Config).GetCustomAttribute<SerializableFileNameAttribute>()?.FileName ?? throw new InvalidOperationException()), config);
    }
}
