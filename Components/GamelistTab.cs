using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Common.Math;
using FoilwalkerTrackerLib.Model;
using FoilwalkerTrackerLib.Networking;
using System;
using System.Linq;

namespace FoilwalkerTracker.Components
{
    internal class GamelistTab(Plugin plugin) : IComponent
    {
        private readonly Plugin plugin = plugin;
        private bool connected = false;
        private FWTGameWrapperSerializable[] wrappers = [];
        private FWTGameWrapperSerializable? selectedGame = null;

        public event EventHandler<GameJoinEventArgs> OnGameJoinRequest;
        public event EventHandler<long> OnGameLeaveRequest;
        public event EventHandler<string[]> OnGameCreateRequest;
        public event EventHandler<EventArgs?> OnGameListRequest;

        private string gameName = "";
        private string gamePass = "";
        public void OnGameListReceived(object? sender, FWTGameWrapperSerializable[] wrappers) { this.wrappers = wrappers; }
        public string getGameString(FWTGameWrapperSerializable game)
        {
            return "[" + game.id + "] " + game.name + " (" + game.playerCount + " players)";
        }

        public void Draw()
        {
            if (plugin.connectionStatus != ConnectionStatus.LOGIN_SUCCESS) { ImGui.Text("Not logged in."); return; }
            if (plugin.currentGame != null)
            {
                ImGui.Text($"Currently playing {plugin.gameName}");
                if (ImGui.Button("Leave game"))
                {
                    OnGameLeaveRequest?.Invoke(this, plugin.gameId);
                }
            }
            else
            {
                var i = 0;
                ImGui.Text("Available games");
                using (var child = ImRaii.Child("gameListFrame", new Vector2(0, 150), true))
                {
                    for (i = 0; i < wrappers.Length; i++)
                    {
                        if (ImGui.Selectable($"[{(wrappers[i].privateGame ? "Private" : "Public" )}] {wrappers[i].name} ({wrappers[i].playerCount} players)"))
                        {
                            selectedGame = wrappers[i];
                        }
                    }
                    if (connected) if (ImGui.Selectable("--- Create new game ---")) { selectedGame = new FWTGameWrapperSerializable("new", -1, 0, false); gameName = Plugin.GetCharacterName() + "'s game"; }
                }
                if (ImGui.Button("Refresh"))
                {
                    OnGameListRequest.Invoke(this, null);
                }

                ImGui.Spacing();
                ImGui.Separator();

                if (selectedGame != null)
                {
                    if (selectedGame.id != -1)
                    {
                        ImGui.Text($"Ready to join {selectedGame.name}");
                        if (selectedGame.privateGame) ImGui.InputText("Password", ref gamePass, flags: ImGuiInputTextFlags.Password);
                        if (ImGui.Button("Join"))
                        {
                            OnGameJoinRequest.Invoke(this, new GameJoinEventArgs() { gameId = selectedGame.id, password = gamePass });
                            gamePass = "mynewsupersecretpassword";
                        }
                    }
                    else
                    {
                        ImGui.InputText("Game name", ref gameName);
                        ImGui.InputText("Password (leave empty for none)", ref gamePass, flags: ImGuiInputTextFlags.Password);
                        ImGui.Text($"Ready to create new game {gameName}");
                        if (ImGui.Button("Join") && gameName.Length > 0)
                        {
                            OnGameCreateRequest.Invoke(this, [gameName, gamePass]);
                        }
                    }
                }
            }
        }

        internal void OnConnectionUpdate(object? sender, ConnectionStatus v)
        {
            connected = v == ConnectionStatus.LOGIN_SUCCESS;
            if (!connected) { selectedGame = null; wrappers = []; }
        }

        public void Dispose() {}

        public struct GameJoinEventArgs { public long gameId; public string password; }
    }
}
