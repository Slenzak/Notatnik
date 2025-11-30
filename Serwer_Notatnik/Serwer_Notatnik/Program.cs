using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Linq;

internal class Program
{
    static ConcurrentDictionary<string, TcpClient> clients = new ConcurrentDictionary<string, TcpClient>();
    static ConcurrentDictionary<string, string> users = new ConcurrentDictionary<string, string>();
    private static readonly string UsersFilePath = "users.json";
    private static void Main(string[] args)
    {
        LoadUsers();
        int port = 12345;
        Console.Write("Enter port number (default 12345): ");
        string? portInput = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(portInput) && int.TryParse(portInput, out int parsedPort) && parsedPort > 0 && parsedPort < 65536)
        {
            port = parsedPort;
        }
        else if (!string.IsNullOrWhiteSpace(portInput))
        {
            Console.WriteLine("Invalid port number. Using default port 12345.");
        }
        
        TcpListener listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        Console.WriteLine($"Server started on port {port}.");
        Console.WriteLine("Listening for connections from any network interface...");
        try
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    Console.WriteLine($"Server IP: {ip}");
                }
            }
        }
        catch
        {
            Console.WriteLine("Could not determine server IP addresses.");
        }
        while (true)
        {
            TcpClient client = listener.AcceptTcpClient();
            Console.WriteLine($"Client connected from: {((System.Net.IPEndPoint)client.Client.RemoteEndPoint).Address}");
            new Thread(() => HandleClient(client)).Start();
        }
    }

    static void LoadUsers()
    {
        if (File.Exists(UsersFilePath))
        {
            try
            {
                string json = File.ReadAllText(UsersFilePath);
                var loadedUsers = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (loadedUsers != null)
                {
                    foreach (var user in loadedUsers)
                    {
                        users.TryAdd(user.Key, user.Value);
                    }
                }
            }
            catch
            {
                Console.WriteLine("Error loading users file.");
            }
        }
    }

    static void SaveUsers()
    {
        try
        {
            var usersDict = users.ToDictionary(x => x.Key, x => x.Value);
            string json = JsonSerializer.Serialize(usersDict);
            File.WriteAllText(UsersFilePath, json);
        }
        catch
        {
            Console.WriteLine("Error saving users file.");
        }
    }

    static void SendComunnicate(TcpClient client, string message, byte typeOfMessege)
    {
        // types:
        // 0x01 note
        // 0x02 server
        // 0x03 error
        // 0xFF connection closure
        if (message is null) { message = string.Empty; }

        byte[] data = Encoding.UTF8.GetBytes(message);
        byte lengthHi = (byte)((data.Length >> 8) & 0xFF);
        byte lengthLo = (byte)(data.Length & 0xFF);
        byte[] frame = new byte[3 + data.Length];
        frame[0] = lengthHi;
        frame[1] = lengthLo;
        frame[2] = typeOfMessege;
        Buffer.BlockCopy(data, 0, frame, 3, data.Length);
        var stream = client.GetStream();
        stream.Write(frame, 0, frame.Length);
        stream.Flush();
    }

    static void HandleClient(TcpClient client)
    {
        NetworkStream networkStream = client.GetStream();
        byte[] headerBuffer = new byte[3];
        while (true)
        {
            try
            {
                int headerBytes = 0;
                while (headerBytes < 3)
                {
                    int bytes = networkStream.Read(headerBuffer, headerBytes, 3 - headerBytes);
                    if (bytes == 0) return;
                    headerBytes += bytes;
                }
                int length = (headerBuffer[0] << 8) | headerBuffer[1];
                byte type = headerBuffer[2];
                byte[] payloadBuffer = new byte[length];
                int payloadBytes = 0;
                while (payloadBytes < length)
                {
                    int bytes = networkStream.Read(payloadBuffer, payloadBytes, length - payloadBytes);
                    if (bytes == 0) return;
                    payloadBytes += bytes;
                }

                string payload = Encoding.UTF8.GetString(payloadBuffer, 0, length);

                if (type == 0x01)
                {
                    HandleNotes(payload, client);
                }
                else if (type == 0x02)
                {
                    if (payload.Length >= 3)
                    {
                        string command = payload.Substring(0, 3);
                        if (command == "CON")
                        {
                            //Connect - format: CONusername|password
                            string rest = payload.Substring(3);
                            int separatorIndex = rest.IndexOf('|');
                            if (separatorIndex == -1)
                            {
                                SendComunnicate(client, "Invalid connection format", 0x03);
                                break;
                            }
                            
                            string clientName = rest.Substring(0, separatorIndex);
                            string password = rest.Substring(separatorIndex + 1);
                            
                            if (users.TryGetValue(clientName, out string? storedPassword))
                            {
                                // User exists - verify password
                                if (storedPassword == password)
                                {
                                    clients.TryAdd(clientName, client);
                                    SendComunnicate(client, "connected", 0x02);
                                    Console.WriteLine($"Client:{clientName} has connected to the server");
                                }
                                else
                                {
                                    SendComunnicate(client, "Invalid password", 0x03);
                                }
                            }
                            else
                            {
                                // New user - create with password
                                users.TryAdd(clientName, password);
                                SaveUsers();
                                clients.TryAdd(clientName, client);
                                SendComunnicate(client, "User created and connected", 0x02);
                                Console.WriteLine($"New user:{clientName} has been created and connected to the server");
                            }
                        }
                        else if (command == "DLN")
                        {
                            //User asks for notes
                            Console.WriteLine($"Client requesting notes");
                            SendNotes(client);
                        }
                    }
                }
                else if (type == 0x03)
                {
                    Console.WriteLine("There has been an error with client\n Error messege: ");
                    Console.WriteLine(payload);
                }
                else if (type == 0xFF)
                {
                    //Disconect
                    clients.TryRemove(payload, out _);
                    Console.WriteLine($"Client:{payload} has disconnected from the server");
                }
            }
            catch { break; }
        }
    }
    // Note template:
    //{ "client name" ="<clients.string>":{
    //  "filename": "value",
    //  "text": "value",
    //  "created": "value in date,second",
    //  "encrypted": "true",
    //  "tags":{"value1","value2" etc}
    //  "version": "the number of edits for example creation 1, 1 edit 2 3 edits 4"
    //}

    static void HandleNotes(string payload, TcpClient client)
    {
        if (payload.Length < 3) 
        {
            Console.WriteLine("Invalid note payload: too short");
            return;
        }
        string command = payload.Substring(0, 3);
        string json = payload.Substring(3);
        string clientName = clients.FirstOrDefault(x => x.Value == client).Key;
        if (string.IsNullOrEmpty(clientName)) 
        {
            Console.WriteLine("Cannot handle note: client not found");
            return;
        }
        string notesFolder = Path.Combine("notes",clientName);
        Directory.CreateDirectory(notesFolder);
        try
        {
            JsonDocument doc = JsonDocument.Parse(json);
            JsonElement note = doc.RootElement;
            string? filename = note.GetProperty("filename").GetString();
            string path = Path.Combine(notesFolder, filename+".json");
            if (command == "NEW")
            {
                //add note
                File.WriteAllText(path,json);
                Console.WriteLine($"Note created: {filename} for client {clientName}");
            } 
            else if (command == "UPD")
            {
                //edit note
                if (!File.Exists(path)) 
                {
                    Console.WriteLine($"Cannot update note: file not found {filename}");
                    return;
                }
                File.WriteAllText(path, json);
                Console.WriteLine($"Note updated: {filename} for client {clientName}");
            }
            else if (command == "DEL")
            {
                //delete note
                if (File.Exists(path))
                {
                    File.Delete(path);
                    Console.WriteLine($"Note deleted: {filename} for client {clientName}");
                }
                else
                {
                    Console.WriteLine($"Cannot delete note: file not found {filename}");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error handling note: {ex.Message}");
        }
    }
    static void SendNotes(TcpClient client)
    {
        string clientName = clients.FirstOrDefault(x => x.Value == client).Key;
        if (string.IsNullOrEmpty(clientName))
        {
            SendComunnicate(client, "[]", 0x01);
            return;
        }

        string notesFolder = Path.Combine("notes", clientName);
        if (!Directory.Exists(notesFolder))
        {
            Directory.CreateDirectory(notesFolder);
            SendComunnicate(client, "[]", 0x01);
            return;
        }

        var files = Directory.GetFiles(notesFolder, "*.json");
        if (files.Length == 0)
        {
            SendComunnicate(client, "[]", 0x01);
            return;
        }

        List<JsonElement> notes = new List<JsonElement>();

        foreach (var file in files)
        {
            try
            {
                string content = File.ReadAllText(file);
                JsonDocument doc = JsonDocument.Parse(content);
                notes.Add(doc.RootElement.Clone());
            }
            catch
            {
                // corrupt files catch
            }
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            writer.WriteStartArray();
            foreach (var n in notes)
            {
                n.WriteTo(writer);
            }
            writer.WriteEndArray();
        }

        string resultJson = Encoding.UTF8.GetString(stream.ToArray());
        SendComunnicate(client, resultJson, 0x01);
    }
}