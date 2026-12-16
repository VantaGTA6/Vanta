using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Materials;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Map;

public class GroundNormalResourceTests
{
    [SkippableFact]
    public void RealGroundNormalAndDecalResources_ReportFormat()
    {
        TestEnv.RequireGame();
        TestEnv.RequireDumps();
        var textures = new Dictionary<ulong,Rpf9FileEntry>();
        foreach(string path in Directory.EnumerateFiles(Path.Combine(TestEnv.GameDir,"data","ttdb"),"*.ttpf",SearchOption.AllDirectories))
        {
            var archive=TestEnv.OpenArchive(Path.GetRelativePath(TestEnv.GameDir,path));
            foreach(var e in archive.AllEntries.OfType<Rpf9FileEntry>())
                if(e.TextureInfo?.Hash64 is ulong h && h!=0) textures[h]=e;
        }
        var sb=new StringBuilder();
        foreach(var (label,hash) in new (string,ulong)[] {
            ("ground normal 0",0x4D4FEA92A298696BUL),
            ("ground normal 1",0x77EE91B0F53351D0UL),
            ("ground normal 2",0xEE3A26AFE6594016UL),
            ("ground normal 3",0x93DB7F3F03EE556BUL),
            ("road normal",0x984614F3CA6C6FD5UL),
            ("road data",0xAA3EEFF23A15DC75UL),
            ("road additional",0x59932052CC65CBEEUL),
            ("yard normal",0x65409E60A9245489UL),
            ("yard data",0x635E3057D23FAAECUL)
        })
        {
            if(!textures.TryGetValue(hash,out var e)) {sb.AppendLine($"{label} {hash:X16}: not in data/ttdb index");continue;}
            var data=e.Archive?.ExtractFile(e);
            var tex=data==null?null:DDSIO.GetTexture(data);
            sb.AppendLine($"{label} {hash:X16}: {(tex==null?"decode failed":$"{tex.Format} {tex.Width}x{tex.Height}")}");
        }
        var dir=Path.GetFullPath(Path.Combine(TestEnv.DumpsDir,"..","diagnostics","key-lento-ground"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"normal-resource-audit.txt"),sb.ToString());
        Assert.Contains("ground normal 0",sb.ToString());
    }
}
