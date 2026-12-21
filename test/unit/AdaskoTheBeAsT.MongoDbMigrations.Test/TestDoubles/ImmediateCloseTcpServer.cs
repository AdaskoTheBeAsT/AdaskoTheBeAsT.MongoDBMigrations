using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

internal sealed class ImmediateCloseTcpServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly Thread _thread;

    public ImmediateCloseTcpServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = (uint)((IPEndPoint)_listener.LocalEndpoint).Port;
        _thread = new Thread(AcceptOnce) { IsBackground = true };
        _thread.Start();
    }

    public uint Port { get; }

    public void Dispose()
    {
#if NET8_0_OR_GREATER
        _listener.Dispose();
#else
        _listener.Stop();
#endif
        _thread.Join(TimeSpan.FromSeconds(2));
    }

    private void AcceptOnce()
    {
        try
        {
            using var client = _listener.AcceptTcpClient();
            using var stream = client.GetStream();
            var unsupportedBanner = System.Text.Encoding.ASCII.GetBytes("SSH-1.0-Unsupported\r\n");
            stream.Write(unsupportedBanner, 0, unsupportedBanner.Length);
            stream.Flush();
            client.Client.Shutdown(SocketShutdown.Send);

            var buffer = new byte[256];
            while (stream.Read(buffer, 0, buffer.Length) > 0)
            {
                // Drain client banner until the client closes after rejecting SSH 1.0.
            }
        }
        catch (IOException ex)
        {
            Debug.WriteLine(ex.Message);
        }
        catch (SocketException ex)
        {
            Debug.WriteLine(ex.Message);
        }
        catch (ObjectDisposedException ex)
        {
            Debug.WriteLine(ex.Message);
        }
    }
}
