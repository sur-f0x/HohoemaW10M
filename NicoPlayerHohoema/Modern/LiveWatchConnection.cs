using System;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json.Linq;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;
namespace NicoPlayerHohoema.Modern
{
    // UWP MessageWebSocket keeps the 15063 networking implementation. Protocol
    // messages follow NiconicoToolkit.Live.WatchSession.Live2WatchSession.
    sealed class LiveWatchConnection : IDisposable
    {
        readonly MessageWebSocket socket=new MessageWebSocket();
        readonly SemaphoreSlim sendGate=new SemaphoreSlim(1,1),receiveGate=new SemaphoreSlim(1,1);
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        readonly Func<JObject,Task> receive;
        Timer heartbeat; bool disposed;
        public LiveWatchConnection(Func<JObject,Task> receive)
        {
            this.receive=receive;
            socket.Control.MessageType=SocketMessageType.Utf8;
            socket.Control.SupportedProtocols.Add("msg.nicovideo.jp#json");
            socket.SetRequestHeader("Origin","https://live.nicovideo.jp");
            socket.SetRequestHeader("User-Agent","niconico.py");
            socket.MessageReceived+=Received;
            socket.Closed+=(s,e)=>{if(!disposed)_=ReportClosedAsync();};
        }
        async Task ReportClosedAsync()
        {
            try{await receive(new JObject{["type"]="disconnect"});}catch(Exception ex){System.Diagnostics.Debug.WriteLine("Live socket close failed: "+ex.GetType().Name);}
        }
        public async Task ConnectAsync(Uri uri,CancellationToken token)
        {
            using(var linked=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token)){
                await socket.ConnectAsync(uri).AsTask(linked.Token);
                await SendAsync(LiveService.StartMessage().ToString(Newtonsoft.Json.Formatting.None));
            }
        }
        async void Received(MessageWebSocket sender,MessageWebSocketMessageReceivedEventArgs args)
        {
            try{
                string text;
                using(var reader=args.GetDataReader()){
                    if(reader.UnconsumedBufferLength>65536)throw new FormatException("Live message too large.");
                    reader.UnicodeEncoding=UnicodeEncoding.Utf8;text=reader.ReadString(reader.UnconsumedBufferLength);
                }
                if(disposed)return;
                var message=JObject.Parse(text);string type=(string)message["type"];
                // Network maintenance must not wait for UI/decoder initialization.
                if(type=="ping"){await SendAsync("{\"type\":\"pong\"}");return;}
                if(type=="seat"){
                        int seconds=(int?)message.SelectToken("data.keepIntervalSec")??0;
                        if(seconds<1||seconds>3600)throw new FormatException("Invalid live seat interval.");
                        heartbeat?.Dispose();heartbeat=new Timer(async _=>{
                            try{await SendAsync("{\"type\":\"keepSeat\"}");}
                            catch(OperationCanceledException){}
                            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Live heartbeat failed: "+ex.GetType().Name);Dispose();await ReportClosedAsync();}
                        },null,TimeSpan.Zero,TimeSpan.FromSeconds(seconds));
                    return;
                }
                await receiveGate.WaitAsync(lifetime.Token);
                try{if(!disposed)await receive(message);}finally{receiveGate.Release();}
            }catch(OperationCanceledException){}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Live message failed: "+ex.GetType().Name);Dispose();await ReportClosedAsync();}
        }
        async Task SendAsync(string message)
        {
            await sendGate.WaitAsync(lifetime.Token);
            try{
                if(disposed)return;
                using(var writer=new DataWriter(socket.OutputStream)){
                    writer.UnicodeEncoding=UnicodeEncoding.Utf8;writer.WriteString(message);
                    try{await writer.StoreAsync().AsTask(lifetime.Token);}finally{writer.DetachStream();}
                }
            }finally{sendGate.Release();}
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;lifetime.Cancel();heartbeat?.Dispose();heartbeat=null;
            socket.MessageReceived-=Received;
            try{socket.Close(1000,"");}catch{}socket.Dispose();
        }
    }
}
