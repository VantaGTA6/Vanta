using System;

namespace Vanta.Core.Shaders;

/// <summary>Opt-in deferred ground preview with height blending, UV0 normals and material tint.
/// The height approximation uses a unit transition factor and four terms.</summary>
public static class VantaFourLayerShader
{
    public const uint Marker = 0x56414E34;
    private static readonly Lazy<byte[]> Compiled = new(() => VantaTwoLayerShader.CompileSource(Source, "VantaFourLayer"));
    public static byte[] Bytecode => Compiled.Value;
    public const string Source = """
        cbuffer Mesh : register(b4) {
            uint TextureStatus : packoffset(c0.x);
            float MeshSmoothness : packoffset(c3.y);
            float MeshMetallicity : packoffset(c3.z);
            float4 First : packoffset(c4);
            float4 Second : packoffset(c6);
            float4 Selectors : packoffset(c7);
        };
        Texture2D L0 : register(t0);
        Texture2D Lookup : register(t3);
        Texture2D L1 : register(t6);
        Texture2D L2 : register(t7);
        Texture2D L3 : register(t8);
        Texture2D N0 : register(t9);
        Texture2D N1 : register(t10);
        Texture2D N2 : register(t11);
        Texture2D N3 : register(t12);
        // Reuse unused PS resource slots, staying below the D3D11 16-sampler limit.
        Texture2D H0 : register(t1);
        Texture2D H1 : register(t2);
        Texture2D H2 : register(t4);
        Texture2D H3 : register(t5);
        Texture2D<float4> HeightConstants : register(t13);
        Texture2D TintMap : register(t14);
        Texture2D<float4> TintConstants : register(t15);
        // Original authored preview pages, supplied explicitly as one sparse snapshot.
        // Resource-only slots: Load performs virtual-neighbour filtering without samplers.
        Texture2D<float4> PageTable : register(t16);
        Texture2D<float4> PageAtlas : register(t17);
        SamplerState S0 : register(s0);
        SamplerState SL : register(s3);
        SamplerState S1 : register(s6);
        SamplerState S2 : register(s7);
        SamplerState S3 : register(s8);
        SamplerState SN0 : register(s9);
        SamplerState SN1 : register(s10);
        SamplerState SN2 : register(s11);
        SamplerState SN3 : register(s12);
        SamplerState STint : register(s14);
        struct In {
            float4 pos : SV_POSITION;
            float3 n : NORMAL0;
            float4 tint : COLOR0;
            float4 control : COLOR1;
            float4 rawColor : COLOR2;
            float2 uv0 : TEXCOORD0;
            float2 uv1 : TEXCOORD1;
            float2 uv2 : TEXCOORD2;
            float4 tangent : TEXCOORD3;
            float3 bitangent : TEXCOORD4;
        };
        struct Out {
            float4 albedo : SV_Target0;
            float4 normal : SV_Target1;
            float4 material : SV_Target2;
            float4 extra : SV_Target3;
        };
        float4 Weights(float3 rgb) {
            rgb=saturate(rgb);
            return float4(rgb,saturate(1-rgb.r-rgb.g-rgb.b));
        }
        float3 Unit(float3 v) { return v*rsqrt(max(dot(v,v),1e-12)); }
        float3 DecodeNormal(float2 rg) {
            float2 xy=rg*2-1;
            return Unit(float3(xy,sqrt(saturate(1-dot(xy,xy)))));
        }
        float4 ApplyHeight(float4 w, float4 h) {
            float4 offset=HeightConstants.Load(int3(0,0,0));
            float4 scale=HeightConstants.Load(int3(1,0,0));
            float4 softness=HeightConstants.Load(int3(2,0,0));
            float4 enabled=HeightConstants.Load(int3(3,0,0));
            float4 b=saturate(max(0.01,(h-offset)*scale)*w);
            float m=max(max(b.x,b.y),max(b.z,b.w));
            if (m<=1e-8) return w;
            // Remove negligible terms before normalization to retain unit total weight.
            float4 d=max(0,pow(b/m,20-19*saturate((softness-.2)*1.75438595))-.001);
            float sum=dot(d,float4(1,1,1,1));
            if (sum<=1e-8) return w;
            float4 chosen=enabled*saturate(d/sum);
            return chosen+max(0,1-dot(chosen,float4(1,1,1,1)))*w;
        }
        float3 ApplyTint(float3 diffuse, float alpha, float3 vertex, float vertexAlpha, float3 macro, uint layer) {
            float textureMode=TintConstants.Load(int3(0,0,0))[layer];
            float textureIntensity=TintConstants.Load(int3(1,0,0))[layer];
            float amount=TintConstants.Load(int3(2,0,0))[layer];
            float vertexMode=TintConstants.Load(int3(3,0,0))[layer];
            float vertexIntensity=TintConstants.Load(int3(4,0,0))[layer];
            float maskScale=TintConstants.Load(int3(5,0,0))[layer];
            bool maskedAmount=TintConstants.Load(int3(6,0,0)).x!=0;
            float3 luminance=float3(.2125,.7154,.0721);
            float mask=saturate(maskScale*((amount>0 && textureMode==0)?1-alpha:alpha));
            float3 vertexTint=vertex*vertexIntensity;
            float3 vertexColour=vertexMode==1?saturate(vertexTint*diffuse):vertexTint*dot(diffuse,luminance);
            float3 tinted=lerp(diffuse,vertexColour,vertexIntensity>0?mask:0);
            float3 textureTint=macro*textureIntensity;
            float3 textureColour=textureMode==1?saturate(textureTint*tinted):textureTint*dot(tinted,luminance);
            float strength=maskedAmount?saturate(amount*alpha):amount;
            float3 result=lerp(tinted,textureColour,textureIntensity>0?strength:0);
            return lerp(result,tinted,vertexAlpha);
        }
        float4 ReadPageTexel(int2 virtualTexel,int2 grid,int tile,int baseTile,int2 atlasSize,int mip) {
            if (any(virtualTexel<0) || any(virtualTexel>=grid*tile)) return 0;
            int2 page=virtualTexel/tile;
            float4 entry=PageTable.Load(int3(page,0));
            if (!(entry.w>0 && entry.w<=1 && entry.z==baseTile && all(entry.xy>=0)
                && all(entry.xy+baseTile<=atlasSize))) return 0;
            int2 atlasTexel=int2(entry.xy)/(1<<mip)+virtualTexel-page*tile;
            return PageAtlas.Load(int3(atlasTexel,mip))*entry.w;
        }
        float4 SamplePageLevel(float2 uv,int2 grid,int baseTile,int2 atlasSize,int mip) {
            int tile=max(1,baseTile>>mip);
            float2 extent=float2(grid*tile);
            float2 centre=uv*extent;
            float2 p=centre-.5;
            int2 lower=int2(floor(p));
            float2 f=frac(p);
            // Filter in logical rather than compact physical space at every level.
            float4 p00=ReadPageTexel(lower,grid,tile,baseTile,atlasSize,mip);
            float4 p10=ReadPageTexel(lower+int2(1,0),grid,tile,baseTile,atlasSize,mip);
            float4 p01=ReadPageTexel(lower+int2(0,1),grid,tile,baseTile,atlasSize,mip);
            float4 p11=ReadPageTexel(lower+int2(1,1),grid,tile,baseTile,atlasSize,mip);
            float4 coverage=lerp(lerp(p00,p10,f.x),lerp(p01,p11,f.x),f.y);
            float2 outer=saturate(min(centre,extent-centre));
            return coverage*min(outer.x,outer.y);
        }
        float3 ApplyPages(float3 baseColour,float2 uv) {
            // Evaluate derivatives before the potentially divergent UV-domain test.
            float2 dx=ddx(uv),dy=ddy(uv);
            if ((TextureStatus & 0x180000u)!=0x180000u || !all(uv>=0) || !all(uv<=1)) return baseColour;
            uint gw,gh,aw,ah,levels;
            PageTable.GetDimensions(gw,gh); PageAtlas.GetDimensions(0,aw,ah,levels);
            float t=PageTable.Load(int3(0,0,0)).z;
            if (!(t>=1 && t<=128) || gw==0 || gh==0 || gw>128 || gh>128 || aw==0 || ah==0 || levels==0) return baseColour;
            int tile=(int)t;
            int2 grid=int2(gw,gh), atlasSize=int2(aw,ah);
            float2 extent=float2(grid*tile);
            float footprint=max(length(dx*extent),length(dy*extent));
            float lod=clamp(log2(max(1,footprint)),0,float(levels-1));
            int lo=(int)floor(lod),hi=min(lo+1,(int)levels-1);
            float4 coverage=SamplePageLevel(uv,grid,tile,atlasSize,lo);
            if(hi!=lo && frac(lod)>0)
                coverage=lerp(coverage,SamplePageLevel(uv,grid,tile,atlasSize,hi),frac(lod));
            return baseColour*(1-saturate(coverage.a))+coverage.rgb;
        }
        Out Main(In i) {
            Out o;
            float4 w=lerp(Weights(Lookup.Sample(SL,i.uv0).rgb),Weights(i.control.rgb),saturate(i.control.a));
            // Handle small compression/quantisation overshoots without adding brightness.
            w /= max(dot(w,float4(1,1,1,1)),1e-6);
            float2 a=i.uv0*First.xy+First.zw;
            float2 b=i.uv1*Second.xy+Second.zw;
            float2 uv0=Selectors.x==1?a:b;
            float2 uv1=Selectors.y==1?a:b;
            float2 uv2=Selectors.z==1?a:b;
            float2 uv3=Selectors.w==1?a:b;
            bool hasHeight=(TextureStatus & 0x1F000u)==0x1F000u;
            bool hasTint=(TextureStatus & 0x6F000u)==0x6F000u;
            float3 c0=L0.Sample(S0,uv0).rgb;
            float3 c1=L1.Sample(S1,uv1).rgb;
            float3 c2=L2.Sample(S2,uv2).rgb;
            float3 c3=L3.Sample(S3,uv3).rgb;
            if (hasHeight || hasTint) {
                float4 d0=H0.Sample(S0,uv0), d1=H1.Sample(S1,uv1);
                float4 d2=H2.Sample(S2,uv2), d3=H3.Sample(S3,uv3);
                // The native vertex-controlled transition and its fifth term need the additional material path.
                if (hasHeight) w=ApplyHeight(w,float4(d0.b,d1.b,d2.b,d3.b));
                if (hasTint) {
                    float3 vertex=lerp(i.rawColor.rgb/12.92,pow((i.rawColor.rgb+0.055)/1.055,2.4),
                        step(0.04045,i.rawColor.rgb));
                    float3 macro=TintMap.Sample(STint,i.uv0).rgb;
                    c0=ApplyTint(c0,d0.a,vertex,i.rawColor.a,macro,0);
                    c1=ApplyTint(c1,d1.a,vertex,i.rawColor.a,macro,1);
                    c2=ApplyTint(c2,d2.a,vertex,i.rawColor.a,macro,2);
                    c3=ApplyTint(c3,d3.a,vertex,i.rawColor.a,macro,3);
                }
            }
            float3 c=c0*w.x+c1*w.y+c2*w.z+c3*w.w;
            o.albedo=float4(ApplyPages(c,i.uv0),1);
            float3 n=dot(i.n,i.n)>1e-12 ? Unit(i.n) : float3(0,0,1);
            // UV0-derived tangent frame only. Layers using UV1 or missing normal maps
            // contribute the geometric normal instead of an incompatible tangent frame.
            float3 flat=float3(0,0,1);
            float3 n0=flat,n1=flat,n2=flat,n3=flat;
            if ((TextureStatus & 256u)!=0) n0=DecodeNormal(N0.Sample(SN0,a).rg);
            if ((TextureStatus & 512u)!=0) n1=DecodeNormal(N1.Sample(SN1,a).rg);
            if ((TextureStatus & 1024u)!=0) n2=DecodeNormal(N2.Sample(SN2,a).rg);
            if ((TextureStatus & 2048u)!=0) n3=DecodeNormal(N3.Sample(SN3,a).rg);
            float3 mixed=n0*w.x+n1*w.y+n2*w.z+n3*w.w;
            float3 t=i.tangent.xyz-n*dot(n,i.tangent.xyz);
            float3 bit=i.bitangent-n*dot(n,i.bitangent);
            // Collapsed or collinear UV frame, or equally opposing samples: keep geometry.
            // For a valid frame, rebuild the orthogonal bitangent using the authored handedness.
            if (dot(mixed,mixed)>1e-12 && dot(t,t)>1e-12 && dot(bit,bit)>1e-12) {
                t=Unit(t);
                float3 orthogonalBit=cross(n,t);
                float orientation=dot(orthogonalBit,Unit(bit));
                if (abs(orientation)>1e-6) {
                    mixed=Unit(mixed);
                    orthogonalBit *= orientation<0 ? -1 : 1;
                    n=Unit(n*mixed.z+t*mixed.x+orthogonalBit*mixed.y);
                }
            }
            o.normal=float4(saturate(n*0.5+0.5),1);
            o.material=float4(saturate(MeshSmoothness),saturate(MeshMetallicity),1,1);
            o.extra=float4(1,0,0,0);
            return o;
        }
        """;
}
