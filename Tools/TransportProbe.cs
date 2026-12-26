using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using TINS.Campaign;
var t=typeof(CampaignProfile).Assembly.GetType("TINS.Campaign.AvenueDatagrams");
const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
var send=t.GetMethod("Send",flags);
var open=t.GetMethod("Open",flags);
var key=new byte[32];
var rng=RandomNumberGenerator.Create();
rng.GetBytes(key);
var wire=(IDisposable)Activator.CreateInstance(t,flags,null,new object[]{key},null);
var sender=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
var receiver=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
try{
receiver.Client.ReceiveTimeout=1000;
var peer=(IPEndPoint)receiver.Client.LocalEndPoint;
IPEndPoint from=null;
uint seq=0;
foreach(int n in new[]{21,1079,1080,1081,8915,21600}){
    var message=new byte[n];
    rng.GetBytes(message);
    Buffer.BlockCopy(BitConverter.GetBytes(41u),0,message,5,4);
    Buffer.BlockCopy(BitConverter.GetBytes(seq+1),0,message,13,4);
    send.Invoke(wire,new object[]{sender,peer,message,n,41u,++seq});
    var list=Enumerable.Range(0,(n+1079)/1080).Select(i=>receiver.Receive(ref from)).Reverse().ToArray();
    var damaged=(byte[])list[0].Clone();
    damaged[12]^=1;
    foreach(var bad in new[]{damaged,list[0].Take(18).ToArray()})
        if((bool)open.Invoke(wire,new object[]{bad,null,0}))throw new Exception("invalid packet");
    for(int i=0;i<list.Length;i++){
        var args2=new object[]{list[i],null,0};
        bool ready=(bool)open.Invoke(wire,args2);
        if(ready!=(i==list.Length-1))throw new Exception("incomplete");
        if(ready && ((int)args2[2]!=n || !((byte[])args2[1]).Take(n).SequenceEqual(message)))throw new Exception("length or payload");
    }
}
return "PASS "+seq+" message sizes";
}finally{sender.Dispose();receiver.Dispose();wire.Dispose();rng.Dispose();}
