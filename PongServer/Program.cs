using System.Net;
using System.Net.Sockets;

namespace PongServer
{
    class Program
    {
        private static TcpListener _tcpListener;
        private static List<ClientConnection> _waitingClients = new List<ClientConnection>();
        private static List<GameRoom> _activeRooms = new List<GameRoom>();
        private static readonly object _lock = new object();

        static void Main(string[] args)
        {
            Console.WriteLine("Starting Pong Server...");
            _tcpListener = new TcpListener(IPAddress.Any, ServerConfig.Port);
            _tcpListener.Start();
            Console.WriteLine($"Server listening on port {ServerConfig.Port}");

            // 启动接受客户端的线程
            Thread acceptThread = new Thread(AcceptClients);
            acceptThread.Start();

            // 主线程可以做一些监控或等待
            Console.WriteLine("Press Enter to stop server.");
            Console.ReadLine();
            //关闭服务器
        }

        static void AcceptClients()
        {
            while (true)
            {
                try
                {
                    TcpClient tcpClient = _tcpListener.AcceptTcpClient();
                    Console.WriteLine("New client connected.");
                    ClientConnection client = new ClientConnection(tcpClient);

                    // 订阅客户端断开事件
                    client.OnDisconnected += (c) => {
                        lock (_lock)
                        {
                            if (_waitingClients.Contains(c))
                            {
                                _waitingClients.Remove(c);
                                Console.WriteLine($"Removed disconnected client from waiting queue.");
                            }
                        }
                    };

                    lock (_lock)
                    {
                        _waitingClients.Add(client);
                    }
                    // 尝试匹配玩家
                    TryMatchPlayers();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Accept error: {ex.Message}");
                }
            }
        }

        static void TryMatchPlayers()
        {
            lock (_lock)
            {
                while (_waitingClients.Count >= 2)
                {
                    // 检查前两个是否仍连接，否则移除并继续
                    if (!_waitingClients[0].IsConnected)
                    {
                        _waitingClients.RemoveAt(0);
                        continue;
                    }
                    if (!_waitingClients[1].IsConnected)
                    {
                        _waitingClients.RemoveAt(1);
                        continue;
                    }

                    // 取出前两个等待客户端
                    ClientConnection player1 = _waitingClients[0];
                    ClientConnection player2 = _waitingClients[1];
                    _waitingClients.RemoveRange(0, 2);

                    // 创建新房间
                    GameRoom room = new GameRoom(player1, player2);

                    // 订阅房间关闭事件
                    room.OnRoomClosed += (closedRoom) => {
                        lock (_lock)
                        {
                            _activeRooms.Remove(closedRoom);
                            Console.WriteLine("Room closed and removed from active rooms.");
                        }
                    };
                    
                    _activeRooms.Add(room);
                    Thread roomThread = new Thread(room.Run);
                    roomThread.Start();

                    Console.WriteLine("Created new room with two players.");
                }
            }
        }
    }
}