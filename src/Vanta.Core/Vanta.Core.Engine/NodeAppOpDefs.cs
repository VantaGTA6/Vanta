using System.Collections.Generic;

namespace Vanta.Core.Engine;

public static class NodeAppOpDefs
{
	public static NodeAppOpDef[] BaseDefs;

	public static Dictionary<NodeAppOpType, NodeAppOpDef> BaseDefsLookup;

	static NodeAppOpDefs()
	{
		BaseDefs = new NodeAppOpDef[25]
		{
			new NodeAppOpDef
			{
				Name = "Vector2",
				Category = "Vector Ops",
				Description = "Construct a new Vector2",
				Type = NodeAppOpType.Vec2,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Vector2
				},
				Inputs = new NodeAppParamDef[2]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "X"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "Y"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Vector3",
				Category = "Vector Ops",
				Description = "Construct a new Vector3",
				Type = NodeAppOpType.Vec3,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Vector3
				},
				Inputs = new NodeAppParamDef[3]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "X"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "Y"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "Z"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Vector4",
				Category = "Vector Ops",
				Description = "Construct a new Vector4",
				Type = NodeAppOpType.Vec4,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Vector4
				},
				Inputs = new NodeAppParamDef[4]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "X"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "Y"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "Z"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "W"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "X",
				Category = "Vector Ops",
				Description = "Take the X component of a vector",
				Type = NodeAppOpType.X,
				NumericType = NodeAppOpNumericType.Vec1Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Float
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Y",
				Category = "Vector Ops",
				Description = "Take the Y component of a vector",
				Type = NodeAppOpType.Y,
				NumericType = NodeAppOpNumericType.Vec2Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Float
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Z",
				Category = "Vector Ops",
				Description = "Take the Z component of a vector",
				Type = NodeAppOpType.Z,
				NumericType = NodeAppOpNumericType.Vec3Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Float
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "W",
				Category = "Vector Ops",
				Description = "Take the W component of a vector",
				Type = NodeAppOpType.W,
				NumericType = NodeAppOpNumericType.Vec4Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Float
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "XY",
				Category = "Vector Ops",
				Description = "Take the X and Y components of a vector",
				Type = NodeAppOpType.XY,
				NumericType = NodeAppOpNumericType.Vec3Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Vector2
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "XYZ",
				Category = "Vector Ops",
				Description = "Take the X, Y and Z components of a Vector4",
				Type = NodeAppOpType.XYZ,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Vector3
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.Vector4
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Add",
				Category = "Math",
				Description = "Add A to B",
				Type = NodeAppOpType.Add,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[2]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "B"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Subtract",
				Category = "Math",
				Description = "Subtract B from A",
				Type = NodeAppOpType.Subtract,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[2]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "B"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Multiply",
				Category = "Math",
				Description = "Multiply A and B",
				Type = NodeAppOpType.Multiply,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[2]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "B"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Divide",
				Category = "Math",
				Description = "Divide A by B",
				Type = NodeAppOpType.Divide,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[2]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "B"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "MultiplyAdd",
				Category = "Math",
				Description = "Multiply A and B then add C",
				Type = NodeAppOpType.MultiplyAdd,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[3]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "B"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "C"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Abs",
				Category = "Math",
				Description = "Absolute Value",
				Type = NodeAppOpType.Abs,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Val"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Lerp",
				Category = "Math",
				Description = "Linear Interpolation",
				Type = NodeAppOpType.Lerp,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[3]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "B"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "Alpha"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Clamp",
				Category = "Math",
				Description = "Restrict the value to a given range",
				Type = NodeAppOpType.Clamp,
				NumericType = NodeAppOpNumericType.Any,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[3]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Val"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Min"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Max"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Saturate",
				Category = "Math",
				Description = "Restrict the value to between 0 and 1",
				Type = NodeAppOpType.Saturate,
				NumericType = NodeAppOpNumericType.Vec1Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Val"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Normalize",
				Category = "Math",
				Description = "Normalize Vector",
				Type = NodeAppOpType.Normalize,
				NumericType = NodeAppOpNumericType.Vec2Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Vec"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "SmoothStep",
				Category = "Math",
				Description = "Simple easing function",
				Type = NodeAppOpType.SmoothStep,
				NumericType = NodeAppOpNumericType.Vec1Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Val"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "SmoothStepInv",
				Category = "Math",
				Description = "Simple easing function inverse",
				Type = NodeAppOpType.SmoothStepInv,
				NumericType = NodeAppOpNumericType.Vec1Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.None
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "Val"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Dot",
				Category = "Math",
				Description = "Vector Dot Product",
				Type = NodeAppOpType.Dot,
				NumericType = NodeAppOpNumericType.Vec2Plus,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Float
				},
				Inputs = new NodeAppParamDef[2]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.None,
						Name = "B"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Cross",
				Category = "Math",
				Description = "Vector Cross Product",
				Type = NodeAppOpType.Cross,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Vector3
				},
				Inputs = new NodeAppParamDef[2]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.Vector3,
						Name = "A"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Vector3,
						Name = "B"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "Noise",
				Category = "Noise",
				Description = "Noise function by Inigo Quilez",
				Type = NodeAppOpType.Noise,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Float
				},
				Inputs = new NodeAppParamDef[1]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.Vector2,
						Name = "UV"
					}
				}
			},
			new NodeAppOpDef
			{
				Name = "TiledNoise",
				Category = "Noise",
				Description = "Tiled Noise function by Inigo Quilez",
				Type = NodeAppOpType.TiledNoise,
				UseParamNames = true,
				Output = new NodeAppParamDef
				{
					Type = BaseFieldType.Float
				},
				Inputs = new NodeAppParamDef[3]
				{
					new NodeAppParamDef
					{
						Type = BaseFieldType.Vector2,
						Name = "UV"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Float,
						Name = "Tile"
					},
					new NodeAppParamDef
					{
						Type = BaseFieldType.Vector2,
						Name = "Seed"
					}
				}
			}
		};
		BaseDefsLookup = new Dictionary<NodeAppOpType, NodeAppOpDef>();
		NodeAppOpDef[] baseDefs = BaseDefs;
		for (int i = 0; i < baseDefs.Length; i++)
		{
			NodeAppOpDef value = baseDefs[i];
			BaseDefsLookup[value.Type] = value;
		}
	}

	public static NodeAppOpDef GetOpDef(NodeAppOpType type)
	{
		if (BaseDefsLookup.TryGetValue(type, out var value))
		{
			return value;
		}
		return default;
	}
}
