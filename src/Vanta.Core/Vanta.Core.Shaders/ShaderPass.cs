using System.Runtime.CompilerServices;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public class ShaderPass
{
	public string Name;

	public ShaderCodeVS VS;

	public ShaderCodeHS HS;

	public ShaderCodeDS DS;

	public ShaderCodeGS GS;

	public ShaderCodePS PS;

	public ShaderCodeCS CS;

	public ShaderPass()
	{
	}

	public ShaderPass(ShaderCodeVS vs, ShaderCodePS ps)
	{
		VS = vs;
		PS = ps;
	}

	public ShaderPass(ShaderCodeVS vs, ShaderCodeGS gs, ShaderCodePS ps)
	{
		VS = vs;
		GS = gs;
		PS = ps;
	}

	public ShaderPass(ShaderCodeVS vs, ShaderCodeHS hs, ShaderCodeDS ds, ShaderCodeGS gs, ShaderCodePS ps)
	{
		VS = vs;
		HS = hs;
		DS = ds;
		GS = gs;
		PS = ps;
	}

	public ShaderPass(ShaderCodeCS cs)
	{
		CS = cs;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Begin(DeviceContext c)
	{
		if (VS != null)
		{
			VS.Begin(c);
		}
		if (HS != null)
		{
			HS.Begin(c);
		}
		if (DS != null)
		{
			DS.Begin(c);
		}
		if (GS != null)
		{
			GS.Begin(c);
		}
		if (PS != null)
		{
			PS.Begin(c);
		}
		if (CS != null)
		{
			CS.Begin(c);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void End(DeviceContext c)
	{
		if (VS != null)
		{
			VS.End(c);
		}
		if (HS != null)
		{
			HS.End(c);
		}
		if (DS != null)
		{
			DS.End(c);
		}
		if (GS != null)
		{
			GS.End(c);
		}
		if (PS != null)
		{
			PS.End(c);
		}
		if (CS != null)
		{
			CS.End(c);
		}
	}
}
