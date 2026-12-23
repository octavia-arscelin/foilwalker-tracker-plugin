using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Common.Math;
using FoilwalkerTrackerLib.Model;
using System;
using System.Linq;

namespace FoilwalkerTracker.Components
{
    internal class TokenTab(Plugin plugin) : IComponent
    {
        private Plugin plugin = plugin;
        private string characterName;
        private long selectedCharacterId;
        private int selectedCharacterComboId = 0;
        private int characterRole;
        private string getRoleName(FWTCharacterRole role) { return Utils.roleNames[role]; }

        private string mobName;
        private long selectedMob;

        public event EventHandler<FWTMob> OnMobCreated;
        public event EventHandler<FWTMob> OnMobRemoved;
        public event EventHandler<FWTCharacter> OnCharacterCreated;
        public event EventHandler<FWTCharacter> OnCharacterRemoved;

        public void Dispose()
        {

        }

        public void Draw()
        {
            if (plugin.connectionStatus != ConnectionStatus.LOGIN_SUCCESS) { ImGui.Text("Not logged in."); return; }
            if (plugin.currentGame == null) { ImGui.Text("Not connected to a game."); return; }

            float tabWidth = plugin.gameAdmin ? ImGui.GetWindowWidth() / 2 : ImGui.GetWindowWidth();
            var charList = plugin.currentGame.GetCharacters().ToList().FindAll(x => plugin.charactersId.Contains(x.id));
            if (charList.Count > 0 && !plugin.charactersId.Contains(selectedCharacterId)) selectedCharacterId = charList.First().id;
            FWTCharacter? selectedCharacter = plugin.currentGame.GetCharacters().FirstOrDefault(x => x?.id == selectedCharacterId, null);

            using (ImRaii.Child("###CharactersSubTab", new Vector2(tabWidth, ImGui.GetWindowHeight())))
            {
                ImGui.Text("Characters");
                ImGui.InputText("Name###CharacterName", ref characterName);
                ImGui.Combo("Role", ref characterRole, Utils.roleNames.Keys.ToArray(), getRoleName, -1);
                if (ImGui.Button("Add character"))
                {
                    var character = new FWTCharacter(characterName, Utils.roleNames.First(x => ((int)x.Key) == characterRole).Key);
                    OnCharacterCreated.Invoke(this, character);
                }
                if (plugin.charactersId.Length > 0)
                {
                    ImGui.Separator();
                    if (ImGui.Combo("###SelectedCharcterCombo", ref selectedCharacterComboId, charList, GetCharacterName)) { selectedCharacterId = charList[selectedCharacterComboId].id; }
                    if (ImGui.Button("Remove character")) OnCharacterRemoved.Invoke(this, selectedCharacter);
                }
            }
            if (plugin.gameAdmin)
            {
                ImGui.SameLine();
                using (ImRaii.Child("###MobsSubTab", new Vector2(tabWidth, ImGui.GetWindowHeight())))
                {
                    ImGui.Text("Mobs");
                    ImGui.InputText("Name###MobName", ref mobName);
                    if (ImGui.Button("Add mob"))
                    {
                        var mob = new FWTMob(mobName);
                        OnMobCreated.Invoke(this, mob);
                    }
                    if (plugin.currentGame.GetMobs().Length > 0)
                    {
                        ImGui.Separator();
                        FWTMob? pres = plugin.currentGame.GetMobs().FirstOrDefault(x => x.id == selectedMob, null);
                        if (pres == null) selectedMob = plugin.currentGame.GetMobs().First().id;
                        FWTMob mob = plugin.currentGame.GetMobs().First(x => x.id == selectedMob);
                        var i = plugin.currentGame.GetMobs().IndexOf(mob);
                        if (ImGui.Combo("Mob", ref i, plugin.currentGame.GetMobs(), getMobName)) { selectedMob = plugin.currentGame.GetMobs()[i].id; }
                        if (ImGui.Button("Remove mob")) OnMobRemoved.Invoke(this, mob);
                    }
                }
            }
        }

        private string getMobName(FWTMob mob)
        {
            return mob.name;
        }

        internal string GetCharacterName(FWTCharacter character)
        {
            return character.name;
        }

    }
}
