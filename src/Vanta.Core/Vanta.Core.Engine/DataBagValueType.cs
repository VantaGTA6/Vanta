namespace Vanta.Core.Engine;

public enum DataBagValueType : byte
{
	None,
	Float,
	Float2,
	Float3,
	Float4,
	Float3x4,
	Float4x4,
	UInt8,
	UInt16,
	UInt32,
	UInt64,
	Int8,
	Int16,
	Int32,
	Int64,
	Double,
	String,
	Array,
	Object,
	Struct,
	Enum8,
	Enum16,
	Enum32,
	Flags32,
	Boolean,
	Hash,
	Char,
	Lookup,
	FnvHash
}
