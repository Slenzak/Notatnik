using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace KlientNotatki.Services
{
    internal class NetworkClient
    {
        private TcpClient _client;
        private NetworkStream _stream;
        private TaskCompletionSource<bool> _connectionConfirmed;


        public event Action<string>? NotesReceived;
        public event Action<string>? ServerMessage;
        public event Action<string>? ErrorMessage;


        public bool IsConnected => _client?.Connected ?? false;


        public async Task<bool> ConnectAsync(string serverIP, string serverPort, string userName, string password)
        {
            _client = new TcpClient();
            _connectionConfirmed = new TaskCompletionSource<bool>();
            try
            {
                string ip = string.IsNullOrWhiteSpace(serverIP) ? "127.0.0.1" : serverIP;
                // Parse port or use default
                if (!int.TryParse(serverPort, out int port) || port <= 0 || port > 65535)
                {
                    port = 12345; // Default port
                }
                await _client.ConnectAsync(ip, port);
                _stream = _client.GetStream();
                SendFrame("CON" + userName + "|" + password, 0x02);
                Task.Run(ReceiveLoop);
                var timeoutTask = Task.Delay(5000);
                var completedTask = await Task.WhenAny(_connectionConfirmed.Task, timeoutTask);
                if (completedTask == _connectionConfirmed.Task)
                {
                    return _connectionConfirmed.Task.Result;
                }
                return false;
            }
            catch { return false; }
        }


        private async Task ReceiveLoop()
        {
            byte[] headerBuffer = new byte[3];


            while (true)
            {
                try
                {
                    int headerBytes = 0;
                    while (headerBytes < 3)
                    {
                        int bytes = await _stream.ReadAsync(headerBuffer, headerBytes, 3 - headerBytes);
                        if (bytes == 0) return;
                        headerBytes += bytes;
                    }
                    int length = (headerBuffer[0] << 8) | headerBuffer[1];
                    byte type = headerBuffer[2];
                    byte[] payloadBuffer = new byte[length];
                    int payloadBytes = 0;
                    while (payloadBytes < length)
                    {
                        int bytes = await _stream.ReadAsync(payloadBuffer, payloadBytes, length - payloadBytes);
                        if (bytes == 0) return;
                        payloadBytes += bytes;
                    }

                    string payload = Encoding.UTF8.GetString(payloadBuffer, 0, length);


                    switch (type)
                    {
                        case 0x01: NotesReceived?.Invoke(payload); break;
                        case 0x02: 
                            ServerMessage?.Invoke(payload);
                            if ((payload == "connected" || payload.StartsWith("User created")) && _connectionConfirmed != null && !_connectionConfirmed.Task.IsCompleted)
                            {
                                _connectionConfirmed.SetResult(true);
                            }
                            break;
                        case 0x03: ErrorMessage?.Invoke(payload); break;
                    }
                }
                catch { break; }
            }
        }


        private void SendFrame(string msg, byte type)
        {
            if (_stream == null || !IsConnected)
            {
                ErrorMessage?.Invoke("Cannot send: not connected to server");
                return;
            }
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(msg);
                byte hi = (byte)((data.Length >> 8) & 0xFF);
                byte lo = (byte)(data.Length & 0xFF);


                byte[] frame = new byte[3 + data.Length];
                frame[0] = hi;
                frame[1] = lo;
                frame[2] = type;
                Buffer.BlockCopy(data, 0, frame, 3, data.Length);


                _stream.Write(frame, 0, frame.Length);
                _stream.Flush();
            }
            catch (Exception ex)
            {
                ErrorMessage?.Invoke($"Error sending data: {ex.Message}");
            }
        }


        public void RequestNotes()
        {
            if (!IsConnected)
            {
                ErrorMessage?.Invoke("Not connected to server");
                return;
            }
            SendFrame("DLN", 0x02);
        }
        
        public void CreateNote(object note)
        {
            if (!IsConnected)
            {
                ErrorMessage?.Invoke("Not connected to server");
                return;
            }
            SendFrame("NEW" + JsonSerializer.Serialize(note), 0x01);
        }
        
        public void UpdateNote(object note)
        {
            if (!IsConnected)
            {
                ErrorMessage?.Invoke("Not connected to server");
                return;
            }
            SendFrame("UPD" + JsonSerializer.Serialize(note), 0x01);
        }

        public void DeleteNote(object note)
        {
            if (!IsConnected)
            {
                ErrorMessage?.Invoke("Not connected to server");
                return;
            }
            SendFrame("DEL" + JsonSerializer.Serialize(note), 0x01);
        }

        public void Disconnect(string userName = "")
        {
            if (_client?.Connected ?? false)
            {
                SendFrame(userName, 0xFF);
            }
            try
            {
                _client?.Close();
            }
            catch { }
        }
    }
}
