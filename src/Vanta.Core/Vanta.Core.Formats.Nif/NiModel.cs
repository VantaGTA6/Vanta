using System.ComponentModel;
using Vanta.Core.Engine;

namespace Vanta.Core.Formats.Nif;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class NiModel : Model
{
}
