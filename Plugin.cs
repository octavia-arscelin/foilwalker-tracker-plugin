using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FoilwalkerTracker.Windows;
using FoilwalkerTrackerLib.Model;
using FoilwalkerTrackerLib.Networking;
using System;

namespace FoilwalkerTracker;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider GameInteropProvider { get; private set; } = null!;

    private const string CommandName = "/fwt";

    public Configuration Configuration { get; init; }
    private readonly HookManager HookManager;

    public readonly WindowSystem WindowSystem = new("Foilwalker Tracker");
    private ConfigWindow ConfigWindow { get; init; }
    private GameRequestsWindow GameRequestsWindow { get; init; }
    private MainWindow MainWindow { get; init; }
    private ClientNetworkingHandler ClientNetworkingHandler { get; init; }

    public ConnectionStatus connectionStatus = ConnectionStatus.OFFLINE;

    public FWTGame? currentGame;
    public long[] charactersId = [];
    public long gameId = -1;
    public string gameName = "";
    public bool gameAdmin = false;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        ClientNetworkingHandler = new ClientNetworkingHandler(this);
        HookManager = new HookManager(this);

        // You might normally want to embed resources and load them from the manifest stream
        // var goatImagePath = Path.Combine(PluginInterface.AssemblyLocation.Directory?.FullName!, "goat.png");

        ConfigWindow = new ConfigWindow(this);
        GameRequestsWindow = new GameRequestsWindow(this);
        MainWindow = new MainWindow(this);

        WindowSystem.AddWindow(ConfigWindow);
        WindowSystem.AddWindow(GameRequestsWindow);
        WindowSystem.AddWindow(MainWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the current context's window."
        });

        // Tell the UI system that we want our windows to be drawn through the window system
        PluginInterface.UiBuilder.Draw += WindowSystem.Draw;

        // This adds a button to the plugin installer entry of this plugin which allows
        // toggling the display status of the configuration ui
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;

        // Adds another button doing the same but for the main ui of the plugin
        PluginInterface.UiBuilder.OpenMainUi += ContextualizedWindowToggle;

        //Chat interaction
        HookManager.OnMessageSelfRoll += MainWindow.tabletopTab.OnMessageSelfRoll;

        //Connection update
        MainWindow.loginTab.OnLoginRequest += OnLoginRequest;
        MainWindow.loginTab.OnLogoffRequest += OnLogoffRequest;
        ClientNetworkingHandler.OnConnectionUpdate += OnConnectionUpdate;
        ClientNetworkingHandler.OnConnectionUpdate += MainWindow.gamelistTab.OnConnectionUpdate;
        ClientNetworkingHandler.OnConnectionUpdate += GameRequestsWindow.OnConnectionUpdate;

        //Gamelist update
        MainWindow.gamelistTab.OnGameListRequest += ClientNetworkingHandler.OnGameListRequest;
        ClientNetworkingHandler.OnGameListReceived += MainWindow.gamelistTab.OnGameListReceived;

        //Game join
        MainWindow.gamelistTab.OnGameCreateRequest += ClientNetworkingHandler.OnGameCreateRequest;
        MainWindow.gamelistTab.OnGameJoinRequest += ClientNetworkingHandler.OnGameJoinRequest;
        ClientNetworkingHandler.OnGameJoin += OnGameJoin;

        //Game update
        ClientNetworkingHandler.OnGameUpdate += MainWindow.tabletopTab.OnGameUpdate;
        ClientNetworkingHandler.OnActionRequestReceived += GameRequestsWindow.OnActionRequestReceived;
        ClientNetworkingHandler.OnActionAcknowledgeReceived += GameRequestsWindow.OnActionAcknowledgeReceived;

        MainWindow.tabletopTab.OnLocalCharacterUpdate += ClientNetworkingHandler.OnLocalCharacterUpdate;
        MainWindow.tabletopTab.OnActionRequest += ClientNetworkingHandler.OnActionRequest;

        MainWindow.tokenTab.OnMobCreated += ClientNetworkingHandler.OnMobCreated;
        MainWindow.tokenTab.OnMobRemoved += ClientNetworkingHandler.OnMobRemoved;
        MainWindow.tokenTab.OnCharacterCreated += ClientNetworkingHandler.OnCharacterCreated;
        MainWindow.tokenTab.OnCharacterRemoved += ClientNetworkingHandler.OnCharacterRemoved;

        GameRequestsWindow.OnRequestAcknowledged += ClientNetworkingHandler.OnRequestAcknowledged;
        GameRequestsWindow.OnRequestDenied += ClientNetworkingHandler.OnRequestDenied;

        MainWindow.gamelistTab.OnGameLeaveRequest += ClientNetworkingHandler.OnGameLeaveRequest;
        ClientNetworkingHandler.OnGameLeaveResponseReceived += OnGameLeave;

        Log.Information($"=== Initialization complete ===");
    }

    public void Dispose()
    {
        // Unregister all actions to not leak anything during disposal of plugin
        PluginInterface.UiBuilder.Draw -= WindowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= ContextualizedWindowToggle;

        WindowSystem.RemoveAllWindows();

        CommandManager.RemoveHandler(CommandName);

        //Chat interaction
        HookManager.OnMessageSelfRoll -= MainWindow.tabletopTab.OnMessageSelfRoll;

        //Connection update
        MainWindow.loginTab.OnLoginRequest -= OnLoginRequest;
        MainWindow.loginTab.OnLogoffRequest -= OnLogoffRequest;
        ClientNetworkingHandler.OnConnectionUpdate -= OnConnectionUpdate;
        ClientNetworkingHandler.OnConnectionUpdate -= MainWindow.gamelistTab.OnConnectionUpdate;
        ClientNetworkingHandler.OnConnectionUpdate -= GameRequestsWindow.OnConnectionUpdate;

        //Gamelist update
        MainWindow.gamelistTab.OnGameListRequest -= ClientNetworkingHandler.OnGameListRequest;
        ClientNetworkingHandler.OnGameListReceived -= MainWindow.gamelistTab.OnGameListReceived;

        //Game join
        MainWindow.gamelistTab.OnGameCreateRequest -= ClientNetworkingHandler.OnGameCreateRequest;
        MainWindow.gamelistTab.OnGameJoinRequest -= ClientNetworkingHandler.OnGameJoinRequest;
        ClientNetworkingHandler.OnGameJoin -= OnGameJoin;

        //Game update
        ClientNetworkingHandler.OnGameUpdate -= MainWindow.tabletopTab.OnGameUpdate;
        ClientNetworkingHandler.OnActionRequestReceived -= GameRequestsWindow.OnActionRequestReceived;
        ClientNetworkingHandler.OnActionAcknowledgeReceived -= GameRequestsWindow.OnActionAcknowledgeReceived;

        MainWindow.tabletopTab.OnLocalCharacterUpdate -= ClientNetworkingHandler.OnLocalCharacterUpdate;
        MainWindow.tabletopTab.OnActionRequest -= ClientNetworkingHandler.OnActionRequest;

        MainWindow.tokenTab.OnMobCreated -= ClientNetworkingHandler.OnMobCreated;
        MainWindow.tokenTab.OnMobRemoved -= ClientNetworkingHandler.OnMobRemoved;
        MainWindow.tokenTab.OnCharacterCreated -= ClientNetworkingHandler.OnCharacterCreated;
        MainWindow.tokenTab.OnCharacterRemoved -= ClientNetworkingHandler.OnCharacterRemoved;

        GameRequestsWindow.OnRequestAcknowledged -= ClientNetworkingHandler.OnRequestAcknowledged;
        GameRequestsWindow.OnRequestDenied -= ClientNetworkingHandler.OnRequestDenied;

        MainWindow.gamelistTab.OnGameLeaveRequest -= ClientNetworkingHandler.OnGameLeaveRequest;
        ClientNetworkingHandler.OnGameLeaveResponseReceived -= OnGameLeave;

        //Final dispose
        ConfigWindow.Dispose();
        GameRequestsWindow.Dispose();
        MainWindow.Dispose();
        HookManager.Dispose();
        ClientNetworkingHandler.Dispose();
    }

    private void OnCommand(string command, string sargs)
    {
        switch (command)
        {
            case "/fwt":
                if (sargs.Length == 0) { ContextualizedWindowToggle(); return; }
                var args = sargs.Split(" ");
                switch (args[0])
                {
                    case "settings":
                        ConfigWindow.Toggle();
                        break;
                }
                break;
            default:
                break;
        }
    }
    
    public void ToggleConfigUi() => ConfigWindow.Toggle();

    private async void OnLoginRequest(object? sender, FWTLoginRequest request)
    {
        OnConnectionUpdate(this, ConnectionStatus.CONNECTING);
        try
        {
            await ClientNetworkingHandler.ConnectToServerAsync(Configuration.ServerHost,Configuration.ServerPort);
            request.userId = GetCharacterIdentifier();
            ClientNetworkingHandler.SendMessage(new FWTMessage(request, MessageType.LOGIN_REQUEST));
        }
        catch (Exception e)
        {
            Log.Error($"=== Connection error ===");
            Log.Error(e.ToString());
        }
    }

    public static string GetCharacterIdentifier()
    {
        if (PlayerState.IsLoaded)
            return PlayerState.CharacterName + "@" + PlayerState.HomeWorld.Value.Name.ToString();
        throw new Exception("Not logged in on a character.");
    }

    public static string GetCharacterName()
    {
        if(PlayerState.IsLoaded) return PlayerState.CharacterName;
        throw new Exception("Not logged in on a character.");
    }

    private void OnConnectionUpdate(object? sender, ConnectionStatus message)
    {
        connectionStatus = message;
        if(message != ConnectionStatus.LOGIN_SUCCESS)
        {
            currentGame = null;
            gameId = -1;
            charactersId = [];
        }
    }

    public static void OutputToLog(string message)
    {
        Log.Info(message);
    }

    internal void OnGameJoin(object? sender, ClientNetworkingHandler.GameJoinResponseEventArgs e)
    {
        currentGame = e.game;
        gameId = e.gameId;
        if (!GameRequestsWindow.IsOpen) GameRequestsWindow.Toggle();
    }

    internal void OnLogoffRequest(object? sender, FWTLogoffRequest e)
    {
        OnGameLeave(this,new FWTGameLeaveResponse() { gameId = gameId });
        ClientNetworkingHandler.OnLogoffRequest();
    }

    private void OnGameLeave(object? sender, FWTGameLeaveResponse e)
    {
        currentGame = null;
        charactersId = [];
        gameId = -1;
        if (GameRequestsWindow.IsOpen) GameRequestsWindow.Toggle();
    }

    private void ContextualizedWindowToggle()
    {
        if (currentGame == null) MainWindow.Toggle();
        else if (!MainWindow.IsOpen && !GameRequestsWindow.IsOpen)
        {
            MainWindow.Toggle();
            GameRequestsWindow.Toggle();
        }
        else
        {
            if (MainWindow.IsOpen) MainWindow.Toggle();
            if (GameRequestsWindow.IsOpen) GameRequestsWindow.Toggle();
        }
        ;
    }
}
