using Dalamud.Bindings.ImGui;
using FoilwalkerTrackerLib.Networking;
using System;
using System.Collections.Generic;
using System.Text;

namespace FoilwalkerTracker.Components
{
    internal class LoginTab(Plugin plugin) : IComponent
    {
        public event EventHandler<FWTLoginRequest> OnLoginRequest;
        public event EventHandler<FWTLogoffRequest> OnLogoffRequest;
        private readonly Plugin plugin = plugin;
        private string password = "";

        public void Dispose()
        {
            
        }

        public void Draw()
        {
            ImGui.Text($"Logging in as {Plugin.GetCharacterIdentifier()}");
            ImGui.InputText("Password", ref password, flags: ImGuiInputTextFlags.Password);

            ImGui.Spacing();
            if (plugin.connectionStatus == ConnectionStatus.LOGIN_SUCCESS)
            {
                if (ImGui.Button("Disconnect"))
                {
                    OnLogoffRequest.Invoke(this, new FWTLogoffRequest());
                }
            }
            else
            {
                if (ImGui.Button("Connect"))
                {
                    OnLoginRequest.Invoke(this,new FWTLoginRequest() { pwd = password });
                    password = "mysupersecretpassword";
                }
            }
            ImGui.SameLine();
            if (ImGui.Button("Settings")) plugin.ToggleConfigUi();

            ImGui.Text($"Status: {Utils.connectionStrings[plugin.connectionStatus]}");
        }
    }
}
