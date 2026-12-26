using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace DeskRewind
{
    internal sealed class CloudListPage
    {
        internal DateTime CachedUtc;
        internal string Json;
        internal bool IsFirst;
    }

    // Read only the active Chromium blockfile index and the response body of
    // an exact, unfiltered recent-list request. Never enumerate file contents,
    // follow continuation pages, inspect response headers or fetch over HTTP.
    internal static class CloudListReader
    {
        private const int MaxPayload=4*1024*1024;
        private static readonly int[] Unit={0,36,256,1024,4096};
        private static readonly string[] Routes={
            "https://chatgpt.com/backend-api/conversations",
            "https://chatgpt.com/__codex-api/conversations",
            "https://chatgpt.com/api/conversations",
            "https://chatgpt.com/conversations"
        };

        internal static List<CloudListPage> Read(string cacheDirectory,Func<byte[],string> decode,bool latestOnly=false)
        {
            if(decode==null)throw new ArgumentNullException("decode");
            using(var cache=new Snapshot(cacheDirectory))return cache.Load(decode,latestOnly);
        }

        // An HTTP cache key may have a partition prefix. Only the last field
        // is a URL. Unknown filters, duplicate keys or encoded routes fail shut.
        private static bool Recent(byte[] key)
        {
            int start=Array.LastIndexOf(key,(byte)' ')+1;
            if(key.Length-start>512)return false;
            for(int i=start;i<key.Length;i++)if(key[i]<33||key[i]>126)return false;
            string url=Encoding.ASCII.GetString(key,start,key.Length-start);
            int q=url.IndexOf('?');
            if(q<0||!Routes.Contains(url.Substring(0,q)))return false;
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(string pair in url.Substring(q+1).Split('&')){
                int sep=pair.IndexOf('=');
                if(sep<1)return false;
                string name=pair.Substring(0,sep),value=pair.Substring(sep+1);
                if(!names.Add(name))return false;
                switch(name){
                    case "offset":if(value!="0")return false;break;
                    case "limit":
                        int limit;
                        if(!Int32.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out limit)
                            ||limit<1||limit>200)return false;
                        break;
                    case "order":if(value!="updated")return false;break;
                    case "hide_snorlax":case "expand":case "is_archived":
                        if(value!="false")return false;break;
                    default:return false;
                }
            }
            return names.Contains("offset")&&names.Contains("limit")&&names.Contains("order");
        }

        private sealed class Candidate
        {
            internal uint Address;
            internal byte[] Entry,Key;
            internal DateTime Stamp;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileInfoData
        {
            public uint Attributes,BirthLow,BirthHigh,AccessLow,AccessHigh,WriteLow,WriteHigh;
            public uint Volume,LengthHigh,LengthLow,Links,IndexHigh,IndexLow;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle,StringBuilder path,uint length,uint flags);
        [DllImport("kernel32.dll")]
        private static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileInfoData info);

        private sealed class Snapshot : IDisposable
        {
            private readonly string directory;
            private readonly Dictionary<string,FileStream> streams=new Dictionary<string,FileStream>();
            private readonly Stopwatch watch=Stopwatch.StartNew();
            private int budget=64*1024*1024;
            private const FileAttributes Forbidden=FileAttributes.ReparsePoint|FileAttributes.Offline|
                (FileAttributes)0x40000|(FileAttributes)0x400000;

            internal Snapshot(string directory)
            {
                if(String.IsNullOrEmpty(directory)||!directory.EndsWith(@"\web\Codex\Default\Cache\Cache_Data",StringComparison.OrdinalIgnoreCase)
                    ||directory[1]!=':'||directory[2]!='\\'||!String.Equals(directory,Path.GetFullPath(directory),StringComparison.OrdinalIgnoreCase)
                    ||new DriveInfo(directory.Substring(0,3)).DriveType!=DriveType.Fixed)throw new InvalidDataException();
                string path=directory.Substring(0,3);
                foreach(string part in directory.Substring(3).Split('\\')){
                    path=Path.Combine(path,part);
                    if((File.GetAttributes(path)&(Forbidden|FileAttributes.Directory))!=FileAttributes.Directory)
                        throw new IOException();
                }
                this.directory=directory;
            }
            public void Dispose(){foreach(var file in streams.Values)file.Dispose();}

            private FileStream Open(string name)
            {
                // Names are constructed exclusively from bounded file numbers.
                string path=Path.Combine(directory,name);
                if((File.GetAttributes(path)&(Forbidden|FileAttributes.Directory))!=0)throw new IOException();
                var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,1,FileOptions.RandomAccess);
                try{
                    FileInfoData info;
                    var target=new StringBuilder(512);
                    uint n=GetFinalPathNameByHandle(f.SafeFileHandle,target,(uint)target.Capacity,0);
                    if(n==0||n>=target.Capacity||!String.Equals(target.ToString(),@"\\?\"+path,StringComparison.OrdinalIgnoreCase)
                        ||!GetFileInformationByHandle(f.SafeFileHandle,out info)||info.Links!=1)throw new IOException();
                    return f;
                }catch{f.Dispose();throw;}
            }
            private byte[] Bytes(string name,long offset,int count)
            {
                if(count<1||count>MaxPayload||offset<0||(budget-=count)<0||watch.ElapsedMilliseconds>5000)
                    throw new InvalidDataException();
                bool external=name.StartsWith("f_",StringComparison.Ordinal);
                FileStream f;
                if(!streams.TryGetValue(name,out f)){
                    f=Open(name);
                    if(!external)streams.Add(name,f);
                }
                try{
                    if(f.Length<offset+count)throw new EndOfStreamException();
                    f.Position=offset;
                    byte[] bytes=new byte[count];
                    for(int i=0;i<count;){
                        int n=f.Read(bytes,i,count-i);
                        if(n==0)throw new EndOfStreamException();
                        i+=n;
                    }
                    return bytes;
                }finally{if(external)f.Dispose();}
            }
            private static uint Field(byte[] b,int p){return BitConverter.ToUInt32(b,p);}
            private byte[] Block(uint addr,int count)
            {
                if((addr&0x80000000)==0)throw new InvalidDataException();
                int type=(int)(addr>>28)&7;
                if(type==0)return Bytes("f_"+(addr&0x0fffffff).ToString("x6",CultureInfo.InvariantCulture),0,count);
                if(type>=Unit.Length||type==1||count>Unit[type]*(1+((addr>>24)&3)))throw new InvalidDataException();
                string name="data_"+((addr>>16)&255).ToString(CultureInfo.InvariantCulture);
                var header=Bytes(name,0,16);
                if(Field(header,0)!=0xc104cac3||Field(header,12)!=Unit[type])throw new InvalidDataException();
                return Bytes(name,8192+(addr&65535)*Unit[type],count);
            }
            private byte[] Key(uint address,byte[] entry)
            {
                int size=BitConverter.ToInt32(entry,32);
                if(size<=0||size>65536)throw new InvalidDataException();
                uint external=Field(entry,36);
                if(external!=0)return Block(external,size);
                var src=Block(address,96+size);
                var key=new byte[size];
                Buffer.BlockCopy(src,96,key,0,size);
                return key;
            }
            private bool Stable(Candidate c)
            {
                return c.Entry.SequenceEqual(Block(c.Address,96))&&c.Key.SequenceEqual(Key(c.Address,c.Entry));
            }

            internal List<CloudListPage> Load(Func<byte[],string> decode,bool latestOnly)
            {
                var header=Bytes("index",0,368);
                uint version=Field(header,4),slots=Field(header,28);
                if(Field(header,0)!=0xc103cac3||(version!=0x20000&&version!=0x20001&&version!=0x30000)
                    ||slots>1048576)throw new InvalidDataException();
                if(slots==0)slots=65536;
                byte[] table=Bytes("index",368,(int)slots*4);
                var seen=new HashSet<uint>();
                var found=new List<Candidate>();
                for(int i=0;i<table.Length;i+=4){
                    uint address=Field(table,i);
                    while(address!=0){
                        if(seen.Count>=131072||!seen.Add(address)||((address>>28)&7)!=2)
                            throw new InvalidDataException();
                        var entry=Block(address,96);
                        uint current=address;
                        address=Field(entry,4);
                        if(Field(entry,20)!=0)continue;
                        byte[] key=Key(current,entry);
                        if(!Recent(key))continue;
                        long micros=BitConverter.ToInt64(entry,24);
                        if(micros<=0||micros>Int64.MaxValue/10)throw new InvalidDataException();
                        var stamp=DateTime.FromFileTimeUtc(micros*10);
                        if(stamp>DateTime.UtcNow.AddMinutes(5)||found.Count>=256)throw new InvalidDataException();
                        found.Add(new Candidate{Address=current,Entry=entry,Key=key,Stamp=stamp});
                    }
                }
                var pages=new List<CloudListPage>();
                int room=16*1024*1024;
                // Choose before decoding. If the newest snapshot cannot be
                // decoded, an earlier page could belong to another account.
                found.Sort((a,b)=>b.Stamp.CompareTo(a.Stamp));
                if(latestOnly&&found.Count>1&&found[0].Stamp==found[1].Stamp)
                    throw new InvalidDataException();
                foreach(var c in found.Take(latestOnly?1:64)){
                    // Stream 1 only. Check the key, metadata and payload twice:
                    // the desktop can replace a cache block while it is open.
                    int size=BitConverter.ToInt32(c.Entry,44);
                    uint addr=Field(c.Entry,60);
                    if(size<1||size>MaxPayload||addr==0||addr==c.Address||addr==Field(c.Entry,36)||
                        addr==Field(c.Entry,56)||addr==Field(c.Entry,64)||addr==Field(c.Entry,68))throw new InvalidDataException();
                    if(!Stable(c))throw new IOException();
                    var payload=Block(addr,size);
                    if(!payload.SequenceEqual(Block(addr,size))||!Stable(c))throw new IOException();
                    string text=decode(payload);
                    if(!Stable(c))throw new IOException();
                    if(String.IsNullOrWhiteSpace(text))continue;
                    if((room-=text.Length)<0)throw new InvalidDataException();
                    pages.Add(new CloudListPage{Json=text,CachedUtc=c.Stamp,IsFirst=true});
                }
                if(!table.SequenceEqual(Bytes("index",368,table.Length)))throw new IOException();
                return pages;
            }
        }
    }
}
