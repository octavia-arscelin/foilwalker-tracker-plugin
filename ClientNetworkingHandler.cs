using foilwalker_commons.Networking;
using FoilwalkerTrackerLib.Model;
using FoilwalkerTrackerLib.Networking;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Serialization;
using static FoilwalkerTracker.Components.GamelistTab;

namespace FoilwalkerTracker
{
    public enum ConnectionStatus
    {
        OFFLINE, CONNECTING, SOCKET_ESTABLISHED, SOCKET_FAILURE, LOGIN_SUCCESS,
        LOGIN_FAILURE, CONNECTION_LOST, AUTHENTICATION_FAILURE, LOGOFF_SUCCESS,
    }

    internal class ClientNetworkingHandler : IDisposable
    {
        private readonly Plugin plugin;
        public event EventHandler<ConnectionStatus> OnConnectionUpdate;
        public event EventHandler<FWTGameWrapperSerializable[]> OnGameListReceived;
        public event EventHandler<GameJoinResponseEventArgs> OnGameJoin;
        public event EventHandler<FWTGame> OnGameUpdate;
        public event EventHandler<FWTActionRequest> OnActionRequestReceived;
        public event EventHandler<FWTActionAcknowledge> OnActionAcknowledgeReceived;
        public event EventHandler<FWTGameLeaveResponse> OnGameLeaveResponseReceived;

        public delegate void FWTMessageHandler(FWTMessage message);
        public readonly Dictionary<MessageType, FWTMessageHandler> handlers;

        private TcpClient? client;
        private SslStream? stream;
        private FWTToken? token;

        public ClientNetworkingHandler(Plugin plugin)
        {
            this.plugin = plugin;
            handlers = new Dictionary<MessageType, FWTMessageHandler>()
            {
                { MessageType.LOGIN_RESPONSE, HandleLoginResponse },
                { MessageType.LOGOFF_RESPONSE, HandleLogoffResponse },
                { MessageType.GAMELIST_RESPONSE, HandleGameListResponse },
                { MessageType.GAMEJOIN_RESPONSE, HandleGameJoinResponse },
                { MessageType.GAME_UPDATE, HandleGameUpdate },
                { MessageType.ACTION_REQUEST, HandleActionRequest },
                { MessageType.ACTION_ACKNOWLEDGE, HandleActionAcknowledge },
                { MessageType.GAMELEAVE_RESPONSE, HandleGameLeaveResponse },
            };
        }

        public async Task<int> ConnectToServerAsync(string host, int port)
        {
            client = new TcpClient();
            await client.ConnectAsync(host, port);
            stream = new SslStream(client.GetStream(), false, new RemoteCertificateValidationCallback(ValidateServerCertificate), null);
            try
            {
                await stream.AuthenticateAsClientAsync(host, null, SslProtocols.Tls12 | SslProtocols.Tls13, true);
                OnConnectionUpdate.Invoke(this, ConnectionStatus.SOCKET_ESTABLISHED);
                Task.Run(() => ReceiveMessagesAsync());
                return 0;
            }
            catch (AuthenticationException ex)
            {
                OnConnectionUpdate.Invoke(this, ConnectionStatus.AUTHENTICATION_FAILURE);
                Plugin.OutputToLog(ex.Message);
                return -5;
            }
            catch (Exception ex)
            {
                OnConnectionUpdate.Invoke(this, ConnectionStatus.SOCKET_FAILURE);
                Plugin.OutputToLog(ex.Message);
                return -1;
            }
        }

        private bool ValidateServerCertificate(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors sslPolicyErrors)
        {
            if (sslPolicyErrors == SslPolicyErrors.None) return true;
            Plugin.OutputToLog($"Certificate error: {sslPolicyErrors}");
            return false;
        }

        public int SendMessage(FWTMessage message)
        {
            if (stream == null) return -1;
            message.token = token;
            XmlSerializer serializer = new(typeof(FWTMessage));
            serializer.Serialize(stream, message);
            return 0;
        }

        public async Task ReceiveMessagesAsync()
        {
            while (true)
            {
                try
                {
                    MemoryStream inputStream = new();
                    var bytes = new byte[65536];
                    var off = stream.Read(bytes, 0, bytes.Length);
                    if (off == 0) break;
                    var indexes = Regex.Matches(Encoding.ASCII.GetString(bytes.Take(off).ToArray()), "<\\?xml.*?</message>", RegexOptions.Singleline);
                    foreach (Match index in indexes)
                    {
                        var memoryStream = new MemoryStream();
                        memoryStream.Write([.. bytes.Skip(index.Index).Take(index.Length)], 0, index.Length);
                        memoryStream.Seek(0, SeekOrigin.Begin);
                        XmlSerializer xmlSerializer = new(typeof(FWTMessage));
                        if (xmlSerializer.Deserialize(memoryStream) is FWTMessage message) handlers[message.operation]?.Invoke(message);
                    }
                }
                catch (Exception ex)
                {
                    Plugin.OutputToLog(ex.Message);
                    if (ex.InnerException != null)
                    {
                        Plugin.OutputToLog(ex.InnerException.Message);
                    }
                    Plugin.OutputToLog("Unhandled exception : disconnecting");
                    stream?.Dispose();
                    client?.Dispose();
                    OnConnectionUpdate(this, ConnectionStatus.CONNECTION_LOST);
                    break;
                }
            }
            OnConnectionUpdate.Invoke(this, ConnectionStatus.OFFLINE);
        }
        
        private void HandleGameLeaveResponse(FWTMessage message)
        {
            FWTGameLeaveResponse response = (FWTGameLeaveResponse)message.data;
            if (response.gameId == plugin.gameId)
            {
                OnGameLeaveResponseReceived.Invoke(this, response);
            }
        }

        private void HandleActionAcknowledge(FWTMessage message)
        {
            FWTActionAcknowledge response = (FWTActionAcknowledge)message.data;
            if (response.gameId == plugin.gameId)
            {
                OnActionAcknowledgeReceived.Invoke(this, response);
            }
        }
        

        private void HandleActionRequest(FWTMessage message)
        {
            FWTActionRequest response = (FWTActionRequest)message.data;
            if (response.gameId == plugin.gameId)
            {
                OnActionRequestReceived.Invoke(this, response);
            }
        }
        
        private void HandleGameUpdate(FWTMessage message)
        {
            FWTGameUpdate response = (FWTGameUpdate)message.data;
            if (response.game != null)
            {
                OnGameUpdate.Invoke(this, response.game);
                plugin.charactersId = response.clientCharacters;
            }
        }

        private void HandleGameJoinResponse(FWTMessage message)
        {
            FWTGameJoinResponse response = (FWTGameJoinResponse)message.data;
            if (response.status == 0 && response.game != null)
            {
                OnGameJoin.Invoke(this, new GameJoinResponseEventArgs(response.game, response.gameId, response.admin));
                plugin.gameName = response.gameName;
                plugin.gameAdmin = response.admin;
            }
        }

        private void HandleLoginResponse(FWTMessage message)
        {
            FWTLoginResponse response = (FWTLoginResponse)message.data;
            if (response.status == 0 || response.status == 2)
            {
                OnConnectionUpdate.Invoke(this, ConnectionStatus.LOGIN_SUCCESS);
                token = response.token;
                SendMessage(new FWTMessage(new FWTGameListRequest(), MessageType.GAMELIST_REQUEST));
            }
            else { OnConnectionUpdate.Invoke(this, ConnectionStatus.LOGIN_FAILURE); }
        }

        private void HandleLogoffResponse(FWTMessage message)
        {
            OnConnectionUpdate.Invoke(this, ConnectionStatus.LOGOFF_SUCCESS);
        }


        private void HandleGameListResponse(FWTMessage message)
        {
            FWTGameListResponse response = (FWTGameListResponse)message.data;
            OnGameListReceived.Invoke(this, response.gameArray);
        }

        public void Dispose()
        {
            client?.Dispose();
            stream?.Dispose();
        }

        internal void OnGameListRequest(object? sender, EventArgs? e)
        {
            SendMessage(new FWTMessage(new FWTGameListRequest(), MessageType.GAMELIST_REQUEST));
        }

        internal void OnLocalCharacterUpdate(object? sender, FWTCharacter e)
        {
            SendMessage(new FWTMessage(new FWTLocalCharacterUpdate() { gameId = plugin.gameId, character = e }, MessageType.LOCALCHARACTER_UPDATE));
        }

        internal void OnMobCreated(object? sender, FWTMob e)
        {
            SendMessage(new FWTMessage(new FWTMobCreateRequest() { gameId = plugin.gameId, mob = e }, MessageType.MOBCREATE_REQUEST));
        }

        internal void OnMobRemoved(object? sender, FWTMob e)
        {
            SendMessage(new FWTMessage(new FWTMobRemoveRequest() { gameId = plugin.gameId, mob = e }, MessageType.MOBREMOVE_REQUEST));
        }

        internal void OnCharacterCreated(object? sender, FWTCharacter e)
        {
            SendMessage(new FWTMessage(new FWTCharacterCreateRequest() { gameId = plugin.gameId, character = e }, MessageType.CHARACTERCREATE_REQUEST));
        }

        internal void OnCharacterRemoved(object? sender, FWTCharacter e)
        {
            SendMessage(new FWTMessage(new FWTCharacterRemoveRequest() { gameId = plugin.gameId, character = e }, MessageType.CHARACTERREMOVE_REQUEST));
        }

        internal void OnActionRequest(object? sender, FWTActionParameters e)
        {
            if (e.target == null) return;
            SendMessage(new FWTMessage(new FWTActionRequest() { gameId = plugin.gameId, parameters = e }, MessageType.ACTION_REQUEST));
        }

        internal void OnRequestAcknowledged(object? sender, long e)
        {
            SendMessage(new FWTMessage(new FWTActionAcknowledge() {gameId = plugin.gameId, requestId = e, accepted = true },MessageType.ACTION_ACKNOWLEDGE));
        }

        internal void OnRequestDenied(object? sender, long e)
        {
            SendMessage(new FWTMessage(new FWTActionAcknowledge() { gameId = plugin.gameId, requestId = e, accepted = false }, MessageType.ACTION_ACKNOWLEDGE));
        }

        internal void OnLogoffRequest()
        {
            SendMessage(new FWTMessage(new FWTLogoffRequest(), MessageType.LOGOFF_REQUEST));
        }

        internal void OnGameCreateRequest(object? sender, string[] e)
        {
            if (plugin.connectionStatus == ConnectionStatus.LOGIN_SUCCESS && plugin.currentGame == null && e.Length == 2)
            {
                SendMessage(new FWTMessage(new FWTGameCreateRequest() { name = e[0], pass = e[1] }, MessageType.GAMECREATE_REQUEST));
            }
        }

        internal void OnGameJoinRequest(object? sender, GameJoinEventArgs e)
        {
            if (plugin.connectionStatus == ConnectionStatus.LOGIN_SUCCESS && plugin.currentGame == null)
            {
                SendMessage(new FWTMessage(new FWTGameJoinRequest() { gameId = e.gameId, pass = e.password }, MessageType.GAMEJOIN_REQUEST));
            }
        }

        internal void OnGameLeaveRequest(object? sender, long e)
        {
            if (plugin.connectionStatus == ConnectionStatus.LOGIN_SUCCESS && plugin.currentGame != null)
            {
                SendMessage(new FWTMessage(new FWTGameLeaveRequest() { gameId = e }, MessageType.GAMELEAVE_REQUEST));
            }
        }

        internal class GameJoinResponseEventArgs(FWTGame game, long gameId, bool admin)
        {
            public FWTGame game = game;
            public long gameId = gameId;
            public bool admin = admin;
        }
    }
}
