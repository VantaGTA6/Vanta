namespace Vanta.Core.Utilities;

public interface MetaNode
{
	void Read(MetaNodeReader reader);

	void Write(MetaNodeWriter writer);
}
