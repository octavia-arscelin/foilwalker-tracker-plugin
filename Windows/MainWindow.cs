using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility.Raii;
using FoilwalkerTracker.Components;

namespace FoilwalkerTracker.Windows;

public class MainWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    internal readonly LoginTab loginTab;
    internal readonly GamelistTab gamelistTab;
    internal readonly TokenTab tokenTab;
    internal readonly TabletopTab tabletopTab;
    private MainWindowTabs currentTab = MainWindowTabs.Login;

    public MainWindow(Plugin plugin)
    : base("Foilwalker Tracker##FWTrackerMW", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoResize)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(700, 400)
        };

        this.plugin = plugin;
        this.loginTab = new LoginTab(plugin);
        this.gamelistTab = new GamelistTab(plugin);
        this.tokenTab = new TokenTab(plugin);
        this.tabletopTab = new TabletopTab(plugin);
    }

    public void Dispose() {
        loginTab.Dispose();
        gamelistTab.Dispose();
        tokenTab.Dispose();
        tabletopTab.Dispose();
    }

    public override void Draw()
    {
        using (ImRaii.TabBar("##MainTabBar"))
        {
            if (ImGui.TabItemButton("Login", currentTab == MainWindowTabs.Login ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) currentTab = MainWindowTabs.Login;
            if (ImGui.TabItemButton("Games", currentTab == MainWindowTabs.GameList ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) currentTab = MainWindowTabs.GameList;
            if (ImGui.TabItemButton("Tokens", currentTab == MainWindowTabs.Tokens ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) currentTab = MainWindowTabs.Tokens;
            if (ImGui.TabItemButton("Tabletop", currentTab == MainWindowTabs.Tabletop ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None)) currentTab = MainWindowTabs.Tabletop;
        }
        switch (currentTab) { 
        case MainWindowTabs.Login:
            loginTab.Draw();
            break;
        case MainWindowTabs.GameList:
            gamelistTab.Draw();
            break;
        case MainWindowTabs.Tokens:
            tokenTab.Draw(); 
            break;
        case MainWindowTabs.Tabletop:
            tabletopTab.Draw();
            break;
        }
    }

    private enum MainWindowTabs
    {
        Login,GameList,Tokens,Tabletop
    }
}