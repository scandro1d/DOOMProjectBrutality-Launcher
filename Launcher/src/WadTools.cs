// Shared by Builder.exe and the launcher stub (both compile this file).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

static class WadTools
{
    public static readonly HashSet<string> Iwads = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "doom.wad", "doom2.wad", "plutonia.wad", "tnt.wad" };

    // Where a WAD lives inside the game folder: IWADs alone in iwads\ (so GZDoom does not
    // auto-load anything next to them), everything else in wads\.
    public static string RelPath(string wadName)
    {
        return (Iwads.Contains(wadName) ? "iwads\\" : "wads\\") + wadName.ToLowerInvariant();
    }

    public static bool IsIwad(string path)
    {
        try
        {
            using (var fs = File.OpenRead(path))
            {
                var h = new byte[4];
                return fs.Read(h, 0, 4) == 4 && Encoding.ASCII.GetString(h) == "IWAD";
            }
        }
        catch { return false; }
    }

    public static bool IsWad(string path)
    {
        try
        {
            using (var fs = File.OpenRead(path))
            {
                var h = new byte[4];
                if (fs.Read(h, 0, 4) != 4) return false;
                string m = Encoding.ASCII.GetString(h);
                return m == "IWAD" || m == "PWAD";
            }
        }
        catch { return false; }
    }

    // The 2024 re-release nerve.wad uses MAP01-MAP09 plus a UMAPINFO, which would replace the
    // first nine DOOM II maps. Rewrite it the way GZDoom treats the classic BFG nerve.wad:
    // maps become LEVEL01-LEVEL09 and CWILVxx become NWILVxx, so GZDoom's own DOOM II MAPINFO
    // offers "Hell on Earth" and "No Rest for the Living" as two episodes.
    static readonly HashSet<string> NerveDrop = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "GAMECONF", "UMAPINFO", "MAPINFO", "ZMAPINFO", "DEMO1", "DEMO2", "DEMO3", "DEMO4", "M_DOOM", "TITLEPIC", "INTERPIC", "M_EPICOM", "CREDIT", "HELP", "HELP1" };

    public static byte[] ConvertNerve(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 12) throw new InvalidDataException("nerve.wad is not a WAD file.");
        string magic = Encoding.ASCII.GetString(data, 0, 4);
        if (magic != "PWAD" && magic != "IWAD") throw new InvalidDataException("nerve.wad is not a WAD file.");
        int count = BitConverter.ToInt32(data, 4), dirOfs = BitConverter.ToInt32(data, 8);

        var outData = new MemoryStream();
        var dir = new MemoryStream();
        var dw = new BinaryWriter(dir);
        outData.Write(new byte[12], 0, 12);
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            int o = dirOfs + i * 16;
            int pos = BitConverter.ToInt32(data, o), size = BitConverter.ToInt32(data, o + 4);
            string name = Encoding.ASCII.GetString(data, o + 8, 8).TrimEnd('\0');
            if (NerveDrop.Contains(name)) continue;
            if (name.Length == 5 && name.StartsWith("MAP0", StringComparison.OrdinalIgnoreCase) && char.IsDigit(name[4]))
                name = "LEVEL0" + name[4];
            else if (name.StartsWith("CWILV", StringComparison.OrdinalIgnoreCase))
                name = "N" + name.Substring(1);
            int newPos = (int)outData.Position;
            if (size > 0) outData.Write(data, pos, size);
            dw.Write(size > 0 ? newPos : 0);
            dw.Write(size);
            var nb = new byte[8];
            Encoding.ASCII.GetBytes(name.ToUpperInvariant(), 0, Math.Min(8, name.Length), nb, 0);
            dw.Write(nb);
            kept++;
        }
        int newDirOfs = (int)outData.Position;
        dir.Position = 0;
        dir.CopyTo(outData);
        var result = outData.ToArray();
        Encoding.ASCII.GetBytes("PWAD").CopyTo(result, 0);
        BitConverter.GetBytes(kept).CopyTo(result, 4);
        BitConverter.GetBytes(newDirOfs).CopyTo(result, 8);
        return result;
    }
}
