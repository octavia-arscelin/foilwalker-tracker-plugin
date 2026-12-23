using FoilwalkerTrackerLib.Model;
using System;
using System.Collections.Generic;
using System.Text;

namespace FoilwalkerTracker
{
    internal class Utils
    {
        public readonly static Dictionary<FWTCharacterRole, string> roleNames = new() {
            {FWTCharacterRole.TANK,"Tank"},
            {FWTCharacterRole.DPS,"DPS"},
            {FWTCharacterRole.SUPPORT,"Support"}
        };

        public readonly static Dictionary<FWTActionType, string> actionNames = new() {
            {FWTActionType.DAMAGE,"Damage @e1 for @v1"},
            {FWTActionType.HEAL,"Heal @e1 for @v1"},
            {FWTActionType.STAGGER,"Stagger @e1 for @v1"},
            {FWTActionType.MAX_HP, "Set @e1's max HP to @v1"}
        };

        public readonly static Dictionary<ConnectionStatus, string> connectionStrings = new()
        {
            {ConnectionStatus.OFFLINE,"Awaiting connection..."},
            {ConnectionStatus.CONNECTING, "Connecting..." },
            {ConnectionStatus.SOCKET_ESTABLISHED, "Socket established"},
            {ConnectionStatus.SOCKET_FAILURE, "Socket failed to open"},
            {ConnectionStatus.LOGIN_SUCCESS, "Connected"},
            {ConnectionStatus.LOGIN_FAILURE, "Login failed; check your password"},
            {ConnectionStatus.CONNECTION_LOST, "Connection lost"},
            {ConnectionStatus.AUTHENTICATION_FAILURE, "Server certificate was invalid"},
        };
    }
}
