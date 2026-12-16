using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using Vanta.Core.Shaders;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Materials;

public class GroundShaderSignatureTests
{
    [Fact]
    public void ReportInputSignatures()
    {
        var dir=Path.GetFullPath(Path.Combine(TestEnv.DumpsDir,"..","diagnostics","key-lento-ground"));
        Directory.CreateDirectory(dir);
        var sb=new StringBuilder();
        foreach(var (name,code) in new[]{("FourLayer",VantaFourLayerShader.Bytecode),("TwoLayer",VantaTwoLayerShader.Bytecode)})
        {
            Assert.NotNull(code);
            sb.AppendLine(name);
            var expected=new (string Name,int Index,int Register,byte Mask)[] {
                ("SV_POSITION",0,0,15),("NORMAL",0,1,7),("COLOR",0,2,15),
                ("COLOR",1,3,15),("COLOR",2,4,15),("TEXCOORD",0,5,3),
                ("TEXCOORD",1,5,12),("TEXCOORD",2,6,3),
                ("TEXCOORD",3,7,15),("TEXCOORD",4,8,7)
            };
            var actual=new List<(string,int,int,byte)>();
            foreach(var v in Read(code))
            {
                sb.AppendLine($"{v.Name}{v.Index}: register {v.Register} mask {v.Mask:X} used {v.Used:X}");
                actual.Add((v.Name,v.Index,v.Register,v.Mask));
            }
            // Matches DefaultVSDEx output signature (including unused semantic gaps).
            Assert.Equal(expected,actual.ToArray());
        }
        File.WriteAllText(Path.Combine(dir,"pixel-signature-audit.txt"),sb.ToString());
    }
    private static IEnumerable<(string Name,int Index,int Register,byte Mask,byte Used)> Read(byte[] b)
    {
        int n=BitConverter.ToInt32(b,28);
        for(int k=0;k<n;k++)
        {
            int off=BitConverter.ToInt32(b,32+k*4);
            if(Encoding.ASCII.GetString(b,off,4)!="ISGN") continue;
            int start=off+8;
            int count=BitConverter.ToInt32(b,start);
            for(int i=0;i<count;i++)
            {
                int p=start+8+i*24;
                int str=start+BitConverter.ToInt32(b,p);
                int end=Array.IndexOf(b,(byte)0,str);
                yield return (Encoding.ASCII.GetString(b,str,end-str),BitConverter.ToInt32(b,p+4),BitConverter.ToInt32(b,p+16),b[p+20],b[p+21]);
            }
        }
    }
}
