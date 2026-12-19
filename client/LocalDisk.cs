using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace DeskRewind
{
    // A syntactically local path is not proof of a local file. Each use also
    // checks the drive and ancestors without following reparse points.
    internal static class LocalDisk
    {
        private static readonly Regex DeviceName = new Regex(
            @"^(?:CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$) *(?:\.|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string LocalPath(string source)
        {
            if(String.IsNullOrWhiteSpace(source) || source.Length>275)return null;
            string s=source.Trim();
            if(s.StartsWith("sandbox:",StringComparison.OrdinalIgnoreCase))s=s.Substring(8);
            if(s.StartsWith("/",StringComparison.Ordinal))s=s.Substring(1);
            s=s.Replace('/','\\');
            if(s.Length<4 || s.Length>259 || s[1]!=':' || s[2]!='\\' ||
                !((s[0]>='A'&&s[0]<='Z')||(s[0]>='a'&&s[0]<='z'))) return null;
            foreach(string part in s.Substring(3).Split('\\'))
            {
                if(part.Length==0||part.EndsWith(".",StringComparison.Ordinal)||
                   part.Trim()!=part||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                   DeviceName.IsMatch(part))return null;
                foreach(char c in part)
                    if(Char.IsControl(c)||Char.GetUnicodeCategory(c)==UnicodeCategory.Format)return null;
            }
            return s;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileData
        {
            public uint Attributes,BirthLow,BirthHigh,AccessLow,AccessHigh,WriteLow,WriteHigh;
            public uint Volume,LengthHigh,LengthLow,Links,IndexHigh,IndexLow;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        private static extern uint QueryDosDevice(string name,StringBuilder buffer,int capacity);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sec,
                                                        uint disposition,uint flags,IntPtr template);
        [DllImport("kernel32.dll")]
        private static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileData data);

        // Resolve only on a click. Hold the path components without delete
        // sharing through the read or handoff to the Windows file association.
        internal static void Access(string path,bool parentOnly,bool read,Action<SafeFileHandle,long> action)
        {
            if(String.IsNullOrEmpty(path)||path!=LocalPath(path))throw new IOException();
            string drive=path.Substring(0,2);
            var name=new StringBuilder(1024);
            // Exclude mapped drives and SUBST aliases before any path lookup.
            if(QueryDosDevice(drive,name,name.Capacity)==0 ||
               !Regex.IsMatch(name.ToString(),@"^\\Device\\HarddiskVolume[0-9]+$",
                   RegexOptions.CultureInvariant|RegexOptions.IgnoreCase) ||
               new DriveInfo(drive+"\\").DriveType!=DriveType.Fixed)throw new IOException();

            var handles=new List<SafeFileHandle>();
            try {
                string current=drive;
                string[] parts=path.Substring(3).Split('\\');
                for(int i=0;i<parts.Length-(parentOnly?1:0);i++)
                {
                    current+="\\"+parts[i];
                    bool last=i==parts.Length-1;
                    // OPEN_REPARSE_POINT | BACKUP_SEMANTICS. Keep ancestors
                    // open without delete sharing until the operation finishes.
                    var h=CreateFile(current,last&&read?0x80000000u:0,read?1u:3u,IntPtr.Zero,3,0x02200000,IntPtr.Zero);
                    handles.Add(h);
                    FileData meta;
                    if(h.IsInvalid || !GetFileInformationByHandle(h,out meta) ||
                       (meta.Attributes & (0x400 | 0x1000 | 0x40000 | 0x400000))!=0 ||
                       ((meta.Attributes & 0x10)!=0)==last)throw new IOException();
                    if(!last)continue;
                    if(meta.Links!=1)throw new IOException();
                    action(h,((long)meta.LengthHigh<<32)|meta.LengthLow);
                    return;
                }
                if(!parentOnly)throw new IOException();
                action(null,0);
            }
            finally{foreach(var h in handles)h.Dispose();}
        }
    }
}
