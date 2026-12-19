using System.IO;
namespace DeskRewind
{
    internal static class ExportIcon
    {
        public static void Main(string[] args)
        {
            using(var file = File.Create(args[0]))
            using(var icon = StudioArt.CreateIcon()) icon.Save(file);
        }
    }
}
