using System;
using System.IO;
using System.Text;

namespace DeskRewind
{
    internal static class CloudReaderTests
    {
        private const string Route="https://chatgpt.com/backend-api/conversations";
        private const string Params="?offset=0&limit=100&order=updated&is_archived=false";
        private const string Page="{\"items\":[],\"total\":0,\"offset\":0,\"limit\":100}";
        private static void Check(bool ok,string why)
        {
            if(!ok)throw new InvalidOperationException(why);
        }
        private static void Put(byte[] target,int offset,uint value)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value),0,target,offset,4);
        }
        private static uint Address(int row){return 0xa0000000u+(uint)row;}
        private static int Offset(int row){return 8192+row*256;}

        private static void Reject(Action attempt)
        {
            try{attempt();}
            catch(InvalidDataException){return;}
            catch(IOException){return;}
            throw new InvalidOperationException("Invalid or unstable cache was accepted");
        }
        internal static void Run()
        {
            var scratch=Path.Combine(Path.GetTempPath(),"dr-list-"+Guid.NewGuid().ToString("N"));
            var directory=Path.Combine(scratch,@"web\Codex\Default\Cache\Cache_Data");
            var index=Path.Combine(directory,"index");
            var blocks=Path.Combine(directory,"data_0");
            var body=Path.Combine(directory,"f_000002");
            var keyFile=Path.Combine(directory,"f_000001");
            Directory.CreateDirectory(directory);
            try{
                // All invalid rows reference a nonexistent payload. Attempting
                // to open a single one of them must fail the positive test.
                var requests=new[]{
                    "partition "+Route+Params+"&hide_snorlax=false",
                    "https://chatgpt.com/__codex-api/conversations?limit=80&expand=false&order=updated&offset=0",
                    Route+"/00000000-0000-4000-8000-000000000001"+Params,
                    Route+"/00000000-0000-4000-8000-000000000001/messages"+Params,
                    Route+Params+"&project_id=stub",Route+Params+"&q=query",
                    Route+Params.Replace("offset=0","offset=20"),
                    Route+Params.Replace("archived=false","archived=true"),
                    Route+Params+"&expand=true",Route+Params+"&offset=0",
                    Route+Params.Replace("limit=100","limit=201"),
                    Route+Params.Replace("limit=100","limit=0"),
                    Route+Params.Replace("order=updated","order=created"),
                    "https://chatgpt.com.attacker.invalid/backend-api/conversations"+Params,
                    "https://chatgpt.com/../backend-api/conversations"+Params,
                    Route+Params+" https://invalid.example/",Route+"?offset=0&order=updated",
                    Route+Params // inactive
                };
                var directoryTable=new byte[368+64];
                Put(directoryTable,0,0xc103cac3);Put(directoryTable,4,0x30000);
                Put(directoryTable,8,(uint)requests.Length);Put(directoryTable,28,16);
                Put(directoryTable,368,Address(1));
                var data=new byte[Offset(requests.Length+2)];
                Put(data,0,0xc104cac3);Put(data,12,256);
                var stamp=new DateTime(2024,6,1,10,30,0,DateTimeKind.Utc);
                for(int i=0;i<requests.Length;i++){
                    int p=Offset(i+1);
                    if(i+1<requests.Length)Put(data,p+4,Address(i+2));
                    if(i+1==requests.Length)Put(data,p+20,1);
                    Buffer.BlockCopy(BitConverter.GetBytes(stamp.AddMinutes(i).ToFileTimeUtc()/10),0,data,p+24,8);
                    byte[] key=Encoding.ASCII.GetBytes(requests[i]);
                    Put(data,p+32,(uint)key.Length);
                    if(i==1){
                        Put(data,p+36,0x80000001);
                        File.WriteAllBytes(keyFile,key);
                    }else{
                        Check(key.Length<=160,"Fixture key does not fit");
                        Buffer.BlockCopy(key,0,data,p+96,key.Length);
                    }
                    Put(data,p+40,128);Put(data,p+56,0x80000009); // header never read
                    Put(data,p+44,(uint)Page.Length);
                    Put(data,p+60,i==0?Address(requests.Length+1):i==1?0x80000002:0x80000003);
                }
                Buffer.BlockCopy(Encoding.ASCII.GetBytes(Page),0,data,Offset(requests.Length+1),Page.Length);
                File.WriteAllBytes(body,Encoding.ASCII.GetBytes(Page));
                File.WriteAllBytes(blocks,data);
                File.WriteAllBytes(index,directoryTable);
                int decodes=0;
                Func<byte[],string> decode=bytes=>{decodes++;return Encoding.ASCII.GetString(bytes);};
                var pages=CloudListReader.Read(directory,decode);
                Check(decodes==2&&pages.Count==2&&pages[0].IsFirst&&pages[1].IsFirst&&
                    pages[0].Json==Page&&pages[1].Json==Page&&pages[0].CachedUtc==stamp.AddMinutes(1)&&
                    pages[1].CachedUtc==stamp&&pages[1].CachedUtc.Kind==DateTimeKind.Utc,
                    "Page filter, timestamps, long keys or body selection failed");
                decodes=0;
                pages=CloudListReader.Read(directory,decode,true);
                Check(pages.Count==1&&pages[0].CachedUtc==stamp.AddMinutes(1)&&decodes==1,"Latest-only read leaked old pages");
                pages=CloudListReader.Read(directory,bytes=>{decodes++;return null;},true);
                Check(pages.Count==0&&decodes==2,"Unreadable recent page fell back to an earlier account");
                var tied=(byte[])data.Clone();
                Buffer.BlockCopy(data,Offset(2)+24,tied,Offset(1)+24,8);
                File.WriteAllBytes(blocks,tied);
                Reject(()=>CloudListReader.Read(directory,decode,true));
                Check(decodes==2,"Ambiguous snapshots must not be decoded");
                File.WriteAllBytes(blocks,data);
                Reject(()=>CloudListReader.Read(directory,bytes=>{
                    tied[Offset(2)+20]=1;File.WriteAllBytes(blocks,tied);return Page;
                },true));
                File.WriteAllBytes(blocks,data);
                using(File.Open(index,FileMode.Open,FileAccess.Read,FileShare.None))
                    Reject(()=>CloudListReader.Read(directory,decode));
                var originalTable=(byte[])directoryTable.Clone();
                Reject(()=>CloudListReader.Read(directory,bytes=>{
                    Put(directoryTable,368,0);File.WriteAllBytes(index,directoryTable);return Page;
                }));
                Put(directoryTable,4,0x40000);File.WriteAllBytes(index,directoryTable);
                Reject(()=>CloudListReader.Read(directory,decode));
                File.WriteAllBytes(index,originalTable);
                Put(data,Offset(1)+4,Address(1));File.WriteAllBytes(blocks,data);
                Reject(()=>CloudListReader.Read(directory,decode));
                Put(data,Offset(1)+4,Address(2));Put(data,Offset(1)+44,0xffffffff);
                File.WriteAllBytes(blocks,data);
                Reject(()=>CloudListReader.Read(directory,decode));
                Put(data,12,1024);File.WriteAllBytes(blocks,data);
                Reject(()=>CloudListReader.Read(directory,decode));
                Console.WriteLine("PASS cloud list cache: request allowlist, private rows skipped, active blocks, stable reads and locks.");
            }finally{
                foreach(string file in new[]{keyFile,body,blocks,index})if(File.Exists(file))File.Delete(file);
                foreach(var suffix in new[]{@"web\Codex\Default\Cache\Cache_Data",@"web\Codex\Default\Cache",
                                            @"web\Codex\Default",@"web\Codex","web",""}){
                    var dir=Path.Combine(scratch,suffix);
                    if(Directory.Exists(dir))Directory.Delete(dir);
                }
            }
        }
    }
}
