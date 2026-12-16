namespace Vanta.Core.Formats.Nif;

public class BSConnectPointParents : NiExtraData
{
	public int numConnectPoints;

	public BSConnectPoint[] connectPoints;

	public override void Read(NifReader r)
	{
		base.Read(r);
		numConnectPoints = r.ReadInt32();
		connectPoints = new BSConnectPoint[numConnectPoints];
		for (int i = 0; i < numConnectPoints; i++)
		{
			BSConnectPoint bSConnectPoint = new BSConnectPoint();
			bSConnectPoint.Read(r);
			connectPoints[i] = bSConnectPoint;
		}
	}
}
