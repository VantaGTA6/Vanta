using System;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Physics;
using Vanta.Core.Rendering;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class EditorSidebarSettingsPage : EditorSidebarPage
{
	public EditorSidebarSettingsPage(EditorSidebar owner)
		: base(owner, "Settings", 5000)
	{
		UIFieldGroup uIFieldGroup = AddFieldGroup("EditorSettings", "Editor Settings");
		UIFieldGroup uIFieldGroup2 = AddFieldGroup("SimSettings", "Simulation Settings");
		UIFieldGroup uIFieldGroup3 = AddFieldGroup("RenderSettings", "Render Settings");
		string text = EditorScene.HelperRenderModeSetting.GetString();
		uIFieldGroup.AddField(new UIFieldChoicebox("Helpers Mode", string.IsNullOrEmpty(text) ? "Overlay" : text, "Overlay", "Merge", "Replace")
		{
			ChoiceChanged = (string v) =>
			{
				Editor.SetHelperRenderMode(v);
			}
		});
		decimal defaultVal = (decimal)EditorScene.HelperOverlayAlphaSetting.GetFloat();
		UIFieldNumEdit uIFieldNumEdit = new UIFieldNumEdit("Overlay Opacity", defaultVal);
		uIFieldNumEdit.SetMinMax(0m, 1m);
		uIFieldNumEdit.NumChanged = (decimal n) =>
		{
			Editor.SetHelperOverlayAlpha((float)n);
		};
		uIFieldGroup.AddField(uIFieldNumEdit);
		string[] choices = new string[4] { "None", "Shape", "Box", "Sphere" };
		string defaultVal2 = EditorScene.SelectionOutlineTypeSetting.GetString();
		ColourF defaultCol = (ColourF)EditorScene.SelectionOutlineColourSetting.GetVector4();
		uIFieldGroup.AddField(new UIFieldChoiceAndColour("Selection Outline", defaultVal2, defaultCol, choices)
		{
			ChoiceChanged = (string v) =>
			{
				Editor.SetSelectionOutlineType(v);
			},
			ColourChanged = (ColourF c) =>
			{
				Editor.SetSelectionOutlineColour(((Colour)c).ToHexString());
			}
		});
		string defaultVal3 = EditorScene.HoverOutlineTypeSetting.GetString();
		ColourF defaultCol2 = (ColourF)EditorScene.HoverOutlineColourSetting.GetVector4();
		uIFieldGroup.AddField(new UIFieldChoiceAndColour("Hovered Outline", defaultVal3, defaultCol2, choices)
		{
			ChoiceChanged = (string v) =>
			{
				Editor.SetHoverOutlineType(v);
			},
			ColourChanged = (ColourF c) =>
			{
				Editor.SetHoverOutlineColour(((Colour)c).ToHexString());
			}
		});
		string text2 = EditorScene.HoverNameLabelSetting.GetString();
		uIFieldGroup.AddField(new UIFieldChoicebox("Hovered Names", string.IsNullOrEmpty(text2) ? "None" : text2, "None", "Above", "Below")
		{
			ChoiceChanged = (string v) =>
			{
				EditorScene.HoverNameLabelSetting.Set((v == "None") ? "" : v);
			}
		});
		decimal defaultVal4 = (decimal)EditorScene.RotationSnappingSetting.GetFloat();
		UIFieldNumEdit uIFieldNumEdit2 = new UIFieldNumEdit("Snap Angle", defaultVal4, " °");
		uIFieldNumEdit2.SetMinMax(0m, 360m);
		uIFieldNumEdit2.SetIncrement(1m);
		uIFieldNumEdit2.NumChanged = (decimal n) =>
		{
			Editor.SetRotationSnappingDeg((float)n);
		};
		uIFieldGroup.AddField(uIFieldNumEdit2);
		ColourF defaultCol3 = (ColourF)EditorScene.MeshEditorBaseColourSetting.GetVector4();
		uIFieldGroup.AddField(new UIFieldColour("Mesh Faces", defaultCol3)
		{
			ColourChanged = (ColourF c) =>
			{
				Editor.MeshEditor?.SetBaseMeshColour(in c);
			}
		});
		ColourF defaultCol4 = (ColourF)EditorScene.MeshEditorEdgeColourSetting.GetVector4();
		uIFieldGroup.AddField(new UIFieldColour("Mesh Edges", defaultCol4)
		{
			ColourChanged = (ColourF c) =>
			{
				Editor.MeshEditor?.SetEdgeMeshColour(in c);
			}
		});
		string defaultVal5 = FloatUtil.ToString(LevelPhysics.TimeWarp.GetFloat());
		uIFieldGroup2.AddField(new UIFieldDropdown("Speed Multiplier", defaultVal5, true, "0.1", "0.25", "0.5", "0.75", "1", "1.5", "2")
		{
			NumbersOnly = true,
			DropdownChanged = (string v) =>
			{
				if (FloatUtil.TryParse(v, out var f))
				{
					LevelPhysics.TimeWarp.Set(f);
				}
			}
		});
		bool defaultVal6 = LevelPhysics.Gravity.GetBool();
		uIFieldGroup2.AddField(new UIFieldCheckbox("Gravity", defaultVal6)
		{
			CheckedChanged = LevelPhysics.Gravity.Set
		});
		bool defaultVal7 = Weather.WindEnabledSetting.GetBool();
		uIFieldGroup2.AddField(new UIFieldCheckbox("Wind", defaultVal7)
		{
			CheckedChanged = Weather.WindEnabledSetting.Set
		});
		string text3 = HDRScene.TonemapModeSetting.GetString();
		if (string.IsNullOrEmpty(text3))
		{
			text3 = HDRScene.TonemapModeOptions[0];
		}
		uIFieldGroup3.AddField(new UIFieldChoicebox("Tone Mapping", text3, HDRScene.TonemapModeOptions)
		{
			ChoiceChanged = (string v) =>
			{
				HDRScene.TonemapModeSetting.Set(v);
			}
		});
		string text4 = DeferredScene.DebugOutput.GetString();
		if (string.IsNullOrEmpty(text4))
		{
			text4 = "None";
		}
		string[] debugOutputOptions = DeferredScene.DebugOutputOptions;
		uIFieldGroup3.AddField(new UIFieldChoicebox("Debug Render", text4, debugOutputOptions)
		{
			ChoiceChanged = (string v) =>
			{
				DeferredScene.DebugOutput.Set((v == "None") ? "" : v);
			}
		});
		uIFieldGroup3.AddField(new UIFieldChoicebox("Vertex Data Display", Editor.VertexDataMode.ToString(), Enum.GetNames<EditorVertexDataMode>())
		{
			ChoiceChanged = (string v) =>
			{
				Enum.TryParse<EditorVertexDataMode>(v, out var result);
				Editor.VertexDataMode = result;
			}
		});
		UIFieldNumEdit uIFieldNumEdit3 = new UIFieldNumEdit("Vertex Data Index", Editor.VertexDataSemanticInd, null, embedFieldName: false, 0);
		uIFieldNumEdit3.SetMinMax(0m, 7m);
		uIFieldNumEdit3.NumChanged = (decimal v) =>
		{
			Editor.VertexDataSemanticInd = (int)v;
		};
		uIFieldGroup3.AddField(uIFieldNumEdit3);
		uIFieldGroup3.AddField(new UIFieldCheckbox("Wireframe", Editor.VertexDataWireframe)
		{
			CheckedChanged = (bool v) =>
			{
				Editor.VertexDataWireframe = v;
			}
		});
		LoadExpandStates();
	}
}
