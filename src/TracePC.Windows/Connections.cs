using System.Net;
using System.Runtime.InteropServices;
using TracePC.Core;
namespace TracePC.Windows;
public static class Connections
{
    public static IReadOnlyList<Connection> Capture()
    {
        var list=new List<Connection>();
        foreach(bool tcp in new[]{true,false})
        foreach(int family in new[]{2,23})
        {
            int size=0,cls=tcp?5:1;
            uint Call(IntPtr ptr,ref int len)=>tcp?GetExtendedTcpTable(ptr,ref len,false,family,cls,0):GetExtendedUdpTable(ptr,ref len,false,family,cls,0);
            Call(IntPtr.Zero,ref size); if(size<4 || size>64*1024*1024) continue;
            for(int attempt=0;attempt<3;attempt++)
            {
                int allocated=size; IntPtr buffer=Marshal.AllocHGlobal(allocated);
                try
                {
                    uint code=Call(buffer,ref size); if(code==122 && size>allocated && size<=64*1024*1024) continue; if(code!=0) break;
                    int count=Marshal.ReadInt32(buffer); int stride=family==2?(tcp?24:12):(tcp?56:28);
                    if(count<0 || count>(allocated-4)/stride) break;
                    for(int i=0;i<count;i++)
                    {
                        IntPtr row=buffer+4+i*stride;
                        int Read(int o)=>Marshal.ReadInt32(row,o);
                        int Port(int o)=> (ushort)IPAddress.NetworkToHostOrder((short)Read(o));
                        string Address(int o,int port,int scope=-1) { byte[] bytes=new byte[family==2?4:16]; Marshal.Copy(row+o,bytes,0,bytes.Length); var ip=family==2?new IPAddress(bytes):new IPAddress(bytes,(uint)Read(scope)); return new IPEndPoint(ip,Port(port)).ToString(); }
                        string State(int s)=>s switch{1=>"Closed",2=>"Listen",3=>"SYN sent",4=>"SYN received",5=>"Established",6=>"FIN wait 1",7=>"FIN wait 2",8=>"Close wait",9=>"Closing",10=>"Last ACK",11=>"Time wait",12=>"Delete TCB",_=>"Unknown"};
                        if(family==2 && tcp) list.Add(new(Read(20),"TCP4",Address(4,8),Address(12,16),State(Read(0))));
                        if(family==2 && !tcp) list.Add(new(Read(8),"UDP4",Address(0,4),"—","Bound"));
                        if(family==23 && tcp) list.Add(new(Read(52),"TCP6",Address(0,20,16),Address(24,44,40),State(Read(48))));
                        if(family==23 && !tcp) list.Add(new(Read(24),"UDP6",Address(0,20,16),"—","Bound"));
                    }
                    break;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
        }
        return list;
    }
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table,ref int size,[MarshalAs(UnmanagedType.Bool)] bool order,int ipVersion,int tableClass,uint reserved);
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedUdpTable(IntPtr table,ref int size,[MarshalAs(UnmanagedType.Bool)] bool order,int ipVersion,int tableClass,uint reserved);
}
