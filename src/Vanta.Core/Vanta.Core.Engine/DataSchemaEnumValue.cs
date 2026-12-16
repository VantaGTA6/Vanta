using System.ComponentModel;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public interface DataSchemaEnumValue
{
	JenkHash Name { get; set; }

	long Value { get; set; }
}
