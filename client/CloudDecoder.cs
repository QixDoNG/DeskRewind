using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Org.Brotli.Dec;

namespace DeskRewind
{
    // Only small JSON lists are accepted. The caller validates the actual schema.
    // This path deliberately does not consult HTTP response headers.
    internal static class CloudDecoder
    {
        internal const int MaxBytes=4*1024*1024;
        private static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);

        internal static string Decode(byte[] payload)
        {
            if(payload==null||payload.Length==0||payload.Length>MaxBytes)throw new InvalidDataException();
            // Brotli has no magic header. Only try the uncompressed path when
            // the envelope resembles JSON, then retry binary input on bad UTF-8.
            string raw=JsonEnvelope(payload,payload.Length);
            if(raw!=null)return raw;
            var gzip=payload.Length>=18&&payload[0]==0x1f&&payload[1]==0x8b&&payload[2]==8;
            using(var input=new MemoryStream(payload,false))
            using(Stream decoded=gzip?(Stream)new GZipStream(input,CompressionMode.Decompress):new BrotliInputStream(input))
            using(var output=new MemoryStream())
            {
                var buffer=new byte[16384];
                int n;
                // The managed Brotli port returns -1 at EOF.
                while((n=decoded.Read(buffer,0,buffer.Length))>0){
                    if(n>MaxBytes-output.Length)throw new InvalidDataException();
                    output.Write(buffer,0,n);
                }
                if(input.Position!=input.Length||output.Length==0)throw new InvalidDataException();
                if(gzip&&BitConverter.ToUInt32(payload,payload.Length-4)!=output.Length)throw new InvalidDataException();
                string json=JsonEnvelope(output.GetBuffer(),(int)output.Length);
                if(json==null)throw new InvalidDataException();
                return json;
            }
        }

        private static bool Space(byte b){return b==9||b==10||b==13||b==32;}
        private static string JsonEnvelope(byte[] payload,int length)
        {
            int first=length>=3&&payload[0]==0xef&&payload[1]==0xbb&&payload[2]==0xbf?3:0;
            while(first<length&&Space(payload[first]))first++;
            while(length>first&&Space(payload[length-1]))length--;
            if(length-first<2)return null;
            if(!((payload[first]=='{'&&payload[length-1]=='}')||
                 (payload[first]=='['&&payload[length-1]==']')))return null;
            try{return Utf8.GetString(payload,first,length-first);}
            catch(DecoderFallbackException){return null;}
        }
    }
}
