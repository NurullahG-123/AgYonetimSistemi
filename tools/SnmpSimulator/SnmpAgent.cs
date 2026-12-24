using System.Net;
using System.Net.Sockets;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;
using Lextm.SharpSnmpLib.Security;

namespace SnmpSimulator;

/// <summary>SNMP v2c GET ve GETBULK isteklerine UDP üzerinden yanıt veren küçük, salt okunur ajan.</summary>
public class SnmpAgent : IDisposable
{
    private readonly UdpClient _udp;
    private readonly string _community;
    private readonly SortedList<ObjectIdentifier, ISnmpData> _values = new();

    public int Port => ((IPEndPoint)_udp.Client.LocalEndPoint!).Port;

    public SnmpAgent(string address, int port, string community)
    {
        _community = community;
        _udp = new UdpClient(new IPEndPoint(IPAddress.Parse(address), port));
        if (OperatingSystem.IsWindows())
            _udp.Client.IOControl(unchecked((int)0x9800000C), [0], null); // SIO_UDP_CONNRESET: kapanan istemci ajanı durdurmasın.
        _ = Task.Run(ServeAsync);
    }

    public void Set(string oid, ISnmpData value)
    {
        lock (_values) _values[new ObjectIdentifier(oid)] = value;
    }

    private async Task ServeAsync()
    {
        while (true)
        {
            try
            {
                var packet = await _udp.ReceiveAsync();
                var request = MessageFactory.ParseMessages(packet.Buffer, new UserRegistry())[0];
                if (request.Parameters.UserName.ToString() != _community) continue; // Gerçek cihaz gibi sessiz kal.
                var bytes = new ResponseMessage(request.RequestId(), VersionCode.V2, request.Parameters.UserName,
                    ErrorCode.NoError, 0, Answer(request.Pdu())).ToBytes();
                await _udp.SendAsync(bytes, bytes.Length, packet.RemoteEndPoint);
            }
            catch (ObjectDisposedException) { return; }
            catch (Exception ex) when (ex is SocketException or SnmpException) { /* Bozuk paket ajanı durdurmaz. */ }
        }
    }

    private List<Variable> Answer(ISnmpPdu pdu)
    {
        lock (_values)
        {
            if (pdu.TypeCode != SnmpType.GetBulkRequestPdu)
                return pdu.Variables.Select(v => new Variable(v.Id, _values.TryGetValue(v.Id, out var d) ? d : new NoSuchObject())).ToList();

            var after = pdu.Variables[0].Id;
            var next = _values.Where(p => p.Key.CompareTo(after) > 0).Take(pdu.ErrorIndex.ToInt32()) // GETBULK'ta bu alan max-repetitions'tır.
                .Select(p => new Variable(p.Key, p.Value)).ToList();
            return next.Count > 0 ? next : [new Variable(after, new EndOfMibView())];
        }
    }

    public void Dispose()
    {
        _udp.Dispose();
        GC.SuppressFinalize(this);
    }
}
