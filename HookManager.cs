using Dalamud.Hooking;
using Dalamud.Memory;
using Dalamud.Utility.Signatures;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.Text;
using FFXIVClientStructs.STD;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Text;

namespace FoilwalkerTracker
{
    internal unsafe class HookManager : IDisposable
    {
        private readonly Plugin plugin;
        public event EventHandler<int>? OnMessageSelfRoll;
        //blatantly stolen from the deathroll plugin by caitlyn
        [Signature("E8 ?? ?? ?? ?? EB ?? 45 33 C9 4C 8B C6", DetourName = nameof(RandomMessageHandler))]
        private Hook<RandomMessageHandlerDelegate>? RandomMessageHandlerHook { get; set; }
        private delegate void RandomMessageHandlerDelegate(RaptureLogModule* module, int logMessageId, byte* playerName, byte sex, StdDeque<TextParameter>* parameter, byte flags, ushort homeWorldId);

        [Signature("48 89 5C 24 ?? 48 89 6C 24 ?? 56 57 41 56 48 81 EC ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 ?? ?? ?? ?? 0F B7 BC 24", DetourName = nameof(DiceMessageHandler))]
        private Hook<DiceMessageHandlerDelegate>? DiceMessageHandlerHook { get; set; }
        private delegate void DiceMessageHandlerDelegate(RaptureLogModule* module, ushort chatType, byte* userName, void* unused, ushort worldId, ulong accountId, ulong contentId, ushort roll, ushort outOf, uint entityId, byte ident);

        public HookManager(Plugin plugin)
        {
            this.plugin = plugin;
            Plugin.GameInteropProvider.InitializeFromAttributes(this);

            RandomMessageHandlerHook?.Enable();
            DiceMessageHandlerHook?.Enable();
        }

        public void Dispose()
        {
            RandomMessageHandlerHook?.Dispose();
            DiceMessageHandlerHook?.Dispose();
        }

        private void RandomMessageHandler(RaptureLogModule* module, int logMessageId, byte* playerName, byte sex, StdDeque<TextParameter>* parameter, byte flags, ushort homeWorldId)
        {
            try
            {
                var name = MemoryHelper.ReadStringNullTerminated((nint)playerName);
                var world = Plugin.DataManager.GetExcelSheet<World>().GetRow(homeWorldId);
                var fullName = $"{name}@{world.Name}";
                if(fullName == Plugin.GetCharacterIdentifier())
                {
                    var roll = (*parameter)[1].IntValue;
                    //var outOf = logMessageId == 3887 ? (*parameter)[2].IntValue : 0;
                    OnMessageSelfRoll?.Invoke(this, roll);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Unable to process random roll");
            }
            RandomMessageHandlerHook!.Original(module, logMessageId, playerName, sex, parameter, flags, homeWorldId);
        }

        private void DiceMessageHandler(RaptureLogModule* module, ushort chatType, byte* userName, void* unused, ushort worldId, ulong accountId, ulong contentId, ushort roll, ushort outOf, uint entityId, byte ident)
        {
            try
            {
                var name = MemoryHelper.ReadStringNullTerminated((nint)userName);
                var world = Plugin.DataManager.GetExcelSheet<World>().GetRow(worldId);
                var fullName = $"{name}@{world.Name}";
                if (fullName == Plugin.GetCharacterIdentifier())
                {
                    OnMessageSelfRoll?.Invoke(this, roll);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Unable to process dice roll");
            }

            DiceMessageHandlerHook!.Original(module, chatType, userName, unused, worldId, accountId, contentId, roll, outOf, entityId, ident);
        }
    }
}
