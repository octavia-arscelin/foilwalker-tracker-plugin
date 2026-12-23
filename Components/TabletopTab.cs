using Dalamud.Bindings.ImGui;
using Dalamud.Game.Chat;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Common.Math;
using FFXIVClientStructs.FFXIV.Component.GUI;
using FoilwalkerTrackerLib.Model;
using System;
using System.Linq;

namespace FoilwalkerTracker.Components
{

    internal class TabletopTab(Plugin plugin) : IComponent
    {
        private Plugin plugin = plugin;
        private int amount = 0;
        private long targetId = 0;
        private long instigatorId = 0;
        private int instigatorComboId = 0;

        public EventHandler<FWTCharacter> OnLocalCharacterUpdate;
        public EventHandler<FWTActionParameters> OnActionRequest;

        public void Dispose() {}

        public void Draw()
        {
            if (plugin.connectionStatus != ConnectionStatus.LOGIN_SUCCESS) { ImGui.Text("Not logged in."); return; }
            if (plugin.currentGame == null) { ImGui.Text("Not connected to a game."); return; }

            var charList = plugin.currentGame.GetCharacters().ToList().FindAll(x => plugin.charactersId.Contains(x.id));
            if(charList.Count > 0 && !plugin.charactersId.Contains(instigatorId)) instigatorId = charList.First().id;
            FWTEntity? target = plugin.currentGame.entities.FirstOrDefault(x => x?.id == targetId, null);
            FWTEntity? instigator = plugin.currentGame.entities.FirstOrDefault(x => x?.id == instigatorId, null);

            using (ImRaii.Child("###FWTTrackerMainLayout", Vector2.Zero, false, ImGuiWindowFlags.NoScrollbar))
            {
                ImGui.Text("As ");
                ImGui.SameLine(); 
                if(ImGui.Combo("###CharcterCombo",ref instigatorComboId, charList ,GetCharacterName)) { instigatorId = charList[instigatorComboId].id; };
                ImGui.SameLine();
                ImGui.Text($"Targetting {(target != null ? target.name : "...")}");
                ImGui.InputInt("Amount", ref amount);
                if (ImGui.Button("Damage")) OnActionRequest.Invoke(this, new FWTActionParameters(FWTActionType.DAMAGE, instigator, target, amount));
                ImGui.SameLine();
                if (ImGui.Button("Stagger")) OnActionRequest.Invoke(this, new FWTActionParameters(FWTActionType.STAGGER, instigator, target, amount));
                ImGui.SameLine();
                if (ImGui.Button("Heal")) OnActionRequest.Invoke(this, new FWTActionParameters(FWTActionType.HEAL, instigator, target, amount));
                ImGui.SameLine();
                if (ImGui.Button("Max HP")) OnActionRequest.Invoke(this, new FWTActionParameters(FWTActionType.MAX_HP, instigator, target, amount));

                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();

                using (ImRaii.Table("###FWTrackerEntitiesLayout", 2, ImGuiTableFlags.SizingFixedSame))
                {
                    ImGui.TableSetupColumn("Characters", ImGuiTableColumnFlags.WidthStretch);
                    ImGui.TableSetupColumn("Enemies", ImGuiTableColumnFlags.WidthStretch);
                    ImGui.TableHeadersRow();

                    ImGui.TableNextColumn();
                    using (var child = ImRaii.Child("###FWTTrackerCharacters", Vector2.Zero, true))
                    {
                        using (ImRaii.Table("###FWTTrackerCharactersTable", 4, ImGuiTableFlags.SizingFixedFit))
                        {
                            ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthStretch);
                            ImGui.TableSetupColumn("Role");
                            ImGui.TableSetupColumn("Roll");
                            ImGui.TableHeadersRow();

                            foreach (FWTCharacter character in plugin.currentGame.GetCharacters())
                            {
                                Vector4 color = Vector4.Lerp(new Vector4(1f, 0.4f, 0.4f, 1f), Vector4.Lerp(new Vector4(0.4f, 1f, 0.4f, 1f), new Vector4(0.4f, 0.4f, 1f, 1f), (character.health-12) / 12.0f), (float)Math.Pow(character.health, 2) / 144.0f);
                                ImGui.TableNextColumn();
                                if (plugin.charactersId.Contains(character.id)) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.4f, 1f, 0.4f, 1f));
                                if (ImGui.Selectable($"{character.name}###{character.name}-{character.id}")) targetId = character.id;
                                if (plugin.charactersId.Contains(character.id)) ImGui.PopStyleColor();
                                ImGui.SameLine();
                                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize($"{character.health}/{character.maxHealth}").X);
                                ImGui.Text($"{character.health}/{character.maxHealth}");
                                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, color);
                                ImGui.ProgressBar(character.health / (float)character.maxHealth,new Vector2(ImGui.GetContentRegionAvail().X, 6),""); 
                                ImGui.PopStyleColor();

                                ImGui.TableNextColumn();
                                ImGui.Text(Utils.roleNames[character.role]);

                                ImGui.TableNextColumn();
                                ImGui.Text(string.Format("{0:d3}", character.lastRoll));

                                ImGui.TableNextRow();
                            }
                        }
                    }

                    ImGui.TableNextColumn();
                    using (var child = ImRaii.Child("###FWTTrackerMobs", Vector2.Zero, true))
                    {
                        using (ImRaii.Table("###FWTTrackerMobsTable", 3, ImGuiTableFlags.SizingStretchProp))
                        {
                            ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthStretch, 2);
                            ImGui.TableSetupColumn("Damage taken", ImGuiTableColumnFlags.WidthStretch, 2);
                            ImGui.TableSetupColumn("Stagger", ImGuiTableColumnFlags.WidthStretch, 1);
                            ImGui.TableHeadersRow();
                            foreach (FWTMob mob in plugin.currentGame.GetMobs())
                            {
                                ImGui.TableNextColumn();
                                //if (targetId == mob.id) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.4f, 0.4f, 1f));
                                if (ImGui.Selectable($"{mob.name}###{mob.name}-{mob.id}")) targetId = mob.id;
                                //if (targetId == mob.id) ImGui.PopStyleColor();
                                ImGui.TableNextColumn();
                                ImGui.Text($"{mob.damageTaken}");
                                ImGui.TableNextColumn();
                                ImGui.Text($"{mob.stagger}");
                                ImGui.TableNextRow();
                            }
                        }
                    }
                }
            }
        }

        internal void OnMessageSelfRoll(object? sender, int roll)
        {
            if (plugin.currentGame == null) return;
            FWTCharacter? character = plugin.currentGame.GetCharacters().FirstOrDefault(x => x?.id == instigatorId, null);
            if (character == null) return;
            character.lastRoll = roll;
            OnLocalCharacterUpdate.Invoke(this, character);
        }

        internal string GetCharacterName(FWTCharacter character)
        {
            return character.name;
        }

        internal void OnGameUpdate(object? sender, FWTGame e)
        {
            if (plugin.currentGame == null) return;
            plugin.currentGame = e;
        }

        internal long getGameId()
        {
            return plugin.gameId;
        }
    }
}
