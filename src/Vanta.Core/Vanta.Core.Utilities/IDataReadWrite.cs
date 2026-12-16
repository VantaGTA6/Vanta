namespace Vanta.Core.Utilities;

public interface IDataReadWrite
{
	void Read(DataReader r);

	void Write(DataWriter w);
}
