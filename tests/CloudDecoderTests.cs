using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DeskRewind
{
    internal static class CloudDecoderTests
    {
        private static void Check(bool ok){if(!ok)throw new Exception("List decoder check failed");}
        private static void Reject(byte[] value)
        {
            try{CloudDecoder.Decode(value);}
            catch(InvalidDataException){return;}
            catch(IOException){return;}
            throw new Exception("A truncated or oversized list was accepted");
        }

        internal static void Run()
        {
            const string json="{\"items\":[{\"title\":\"October 电影 🦋\",\"update_time\":197217,\"is_archived\":false}],\"offset\":0,\"limit\":51,\"total\":1}";
            byte[] bytes=Encoding.UTF8.GetBytes(json);
            Check(CloudDecoder.Decode(bytes)==json);
            Check(CloudDecoder.Decode(Encoding.UTF8.GetBytes("\uFEFF \r\n"+json+" \t"))==json);
            // Independently encoded with Node's RFC 7932 encoder, including UTF-8 and dictionary matches.
            var br=Convert.FromBase64String("G3MAYCwLbBfbMFZ3SLOp4XjNmklT7okstsgXWd9O+zSF1ywxN31Dp7rmWgSmZqtODpi/nY6FbVF2rMBx+PxTRpSk2YU0GnmW7zYwhYRN/gbLrhEwRz0LZ8uiOVgd");
            Check(CloudDecoder.Decode(br)==json);
            var multi=Convert.FromBase64String("W9f7gd9ILdac4U4tgqe3t3T6SpLbAoET5wMujA==");
            Check(CloudDecoder.Decode(multi)=="{\"x\":\""+new string('z',130000)+"\"}");
            using(var packed=new MemoryStream()){
                using(var gzip=new GZipStream(packed,CompressionMode.Compress,true))gzip.Write(bytes,0,bytes.Length);
                Check(CloudDecoder.Decode(packed.ToArray())==json);
                packed.SetLength(packed.Length-4);Reject(packed.ToArray());
            }
            Array.Resize(ref br,br.Length-1);Reject(br);
            Reject(Convert.FromBase64String("i///PEfRqmKfV6OB"));
            Reject(Convert.FromBase64String("mxIAQPgdB27sxEY7PE4vRbb2Cg6vWXS6+rQkk8BymUzAAT7cZYFz738MAw=="));
            Reject(new byte[0]);Reject(new byte[CloudDecoder.MaxBytes+1]);Reject(null);
            Console.WriteLine("PASS offline Brotli, gzip and UTF-8 lists, corrupt stream rejection and size limits.");
        }
    }
}
