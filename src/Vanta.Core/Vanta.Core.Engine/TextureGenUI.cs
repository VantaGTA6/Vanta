using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Formats.DDS;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class TextureGenUI : UIControl
{
	public enum BackgroundMode
	{
		None,
		Gray,
		Black,
		White,
		Checkerboard
	}

	public enum DisplayMaskMode
	{
		RGBA,
		R,
		G,
		B,
		A
	}

	public UINodeGraph NodeGraph;

	public UINodeGraphSidebar Sidebar;

	public UIFieldNumEdit WidthEdit;

	public UIFieldNumEdit HeightEdit;

	public UIFieldNumEdit CountEdit;

	public UIFieldDropdownEnum<TextureSamplerPreset> SamplerEdit;

	public UIFieldCheckbox GenMipsEdit;

	public UIFieldDropdown ZoomEdit;

	public UISizebox TextureSizebox;

	public UIControl TextureBackground;

	public UIControl TextureDragger;

	public UIControl[] TextureControls;

	public float Tiling = 1f;

	public float CurrentZoom = 1f;

	public float PreviewSpacing;

	public Vector2 StartOffset = new Vector2(0f, 0f);

	private Vector2 DragBeginPos;

	private bool TextureDragging;

	public TextureGen TexGen = new TextureGen("New Texture", 512, 512, 1);

	public TextureGenFile TexGenFile;

	public TextureGenUI(UIControl parent)
	{
		SetDesignSize(parent.DesignSize);
		Anchor = UIAnchor.All;
		NeedsUpdate = true;
		InitNodeGraph(parent);
		InitTexturePreview();
		InitConfigurationPage();
		InitExportPage();
		InitViewPage();
		SetTextureGen(TexGen);
	}

	private void InitNodeGraph(UIControl parent)
	{
		NodeGraph = new UINodeGraph();
		NodeGraph.SetDesignSize(parent.DesignSize - new Vector3(310f, 0f, 0f));
		NodeGraph.SetDesignPosition(310f, 0f);
		NodeGraph.Anchor = UIAnchor.All;
		NodeGraph.OnGraphChanged += NodeGraph_OnGraphChanged;
		NodeGraph.OnGraphNameChanged += NodeGraph_OnGraphNameChanged;
		NodeGraph.SaveAction = SaveFile;
		Add(NodeGraph);
		Sidebar = NodeGraph.Sidebar;
		Sidebar.OutputsArray.SetArrayEditable(editable: false);
	}

	private void InitTexturePreview()
	{
		TextureDragger = new UIControl();
		TextureDragger.SetDesignPosition(StartOffset.X, StartOffset.Y);
		TextureDragger.SetDesignSize(512f, 512f);
		TextureBackground = new UIControl();
		TextureBackground.SetDesignSize(305f, Size.Y);
		TextureBackground.SetDesignPosition(0f, 0f);
		TextureBackground.Anchor = UIAnchor.All;
		TextureBackground.ClipChildren = true;
		TextureBackground.CanFocus = true;
		TextureBackground.CanScroll = true;
		TextureBackground.OnScroll += TextureBackground_OnScroll;
		TextureBackground.OnMouseDown += TextureBackground_OnMouseDown;
		TextureBackground.OnMouseUp += TextureBackground_OnMouseUp;
		TextureBackground.Add(TextureDragger);
		TextureSizebox = new UISizebox();
		TextureSizebox.SetDesignSize(310f, Size.Y);
		TextureSizebox.SetDesignPosition(0f, 0f);
		TextureSizebox.Anchor = UIAnchor.Left | UIAnchor.Top | UIAnchor.Bottom;
		TextureSizebox.MinimumSize.X = 5f;
		TextureSizebox.MaximumSize.X = 10000f;
		TextureSizebox.AllowedResizeDirs = UIAnchor.Right;
		TextureSizebox.HandleSizeRight = 5f;
		TextureSizebox.CanMove = false;
		TextureSizebox.CaptureKeyStrokes = true;
		TextureSizebox.DrawBacking = true;
		TextureSizebox.BackColour = new ColourF(0f, 0f, 0f, 0.8f);
		TextureSizebox.GradColourX = new ColourF(0f, 0f, 0f, -0.2f);
		TextureSizebox.OnUserResized += TextureSizebox_OnUserResized;
		TextureSizebox.Add(TextureBackground);
		Add(TextureSizebox);
	}

	private void InitConfigurationPage()
	{
		UIFieldGroup configurationGroup = Sidebar.ConfigurationGroup;
		WidthEdit = new UIFieldNumEdit("Width", 512m, null, embedFieldName: false, 0);
		WidthEdit.SetMinMax(1m, 4096m);
		WidthEdit.NumEdit.SetAllowDragChange(allow: false);
		WidthEdit.NumChanged = SetWidth;
		configurationGroup.AddField(WidthEdit);
		HeightEdit = new UIFieldNumEdit("Height", 512m, null, embedFieldName: false, 0);
		HeightEdit.SetMinMax(1m, 4096m);
		HeightEdit.NumEdit.SetAllowDragChange(allow: false);
		HeightEdit.NumChanged = SetHeight;
		configurationGroup.AddField(HeightEdit);
		CountEdit = new UIFieldNumEdit("Count", 1m, null, embedFieldName: false, 0);
		CountEdit.SetMinMax(1m, 32m);
		CountEdit.NumEdit.SetAllowDragChange(allow: false);
		CountEdit.NumChanged = SetCount;
		configurationGroup.AddField(CountEdit);
		SamplerEdit = new UIFieldDropdownEnum<TextureSamplerPreset>("Sampler", TextureSamplerPreset.AnisotropicWrap);
		SamplerEdit.EnumValChanged = SetSampler;
		configurationGroup.AddField(SamplerEdit);
		GenMipsEdit = new UIFieldCheckbox("Generate Mips", defaultVal: true);
		GenMipsEdit.CheckedChanged = SetGenMips;
		configurationGroup.AddField(GenMipsEdit);
		UIFieldButtons uIFieldButtons = new UIFieldButtons();
		configurationGroup.AddField(uIFieldButtons);
		UIButton uIButton = uIFieldButtons.AddButton("Rebuild", 0f, 80f);
		uIButton.TextAutoEllipsis = false;
		uIButton.ToolTipText = "Rebuild the current texture";
		uIButton.OnClick += BuildButton_OnClick;
	}

	private void InitExportPage()
	{
		UIFieldGroup uIFieldGroup = Sidebar.AddPage("Export", 1).AddFieldGroup("TexGenExport", "Export");
		uIFieldGroup.AddField(new UIField("[ WORK IN PROGRESS ]", textOnly: true));
		UIFieldButtons uIFieldButtons = new UIFieldButtons();
		uIFieldGroup.AddField(uIFieldButtons);
		uIFieldButtons.AddButton("Save CXTG", 10f, 80f, UIAnchor.Left).OnClick += SaveCxtgButton_OnClick;
		uIFieldButtons.AddButton("Save CXTP", 100f, 80f, UIAnchor.Left).OnClick += SaveCxtpButton_OnClick;
		uIFieldButtons.AddButton("Save DDS", 190f, 80f, UIAnchor.Left).OnClick += SaveDdsButton_OnClick;
		UIFieldButtons uIFieldButtons2 = new UIFieldButtons();
		uIFieldGroup.AddField(uIFieldButtons2);
		uIFieldButtons2.AddButton("Open CXTG", 10f, 80f, UIAnchor.Left).OnClick += OpenCxtgButton_OnClick;
	}

	private void InitViewPage()
	{
		UIFieldGroup uIFieldGroup = Sidebar.ViewPage.AddFieldGroup("TexGenView", "Texture Preview");
		uIFieldGroup.AddField(new UIField("[ WORK IN PROGRESS ]", textOnly: true));
		UIFieldDropdownEnum<BackgroundMode> uIFieldDropdownEnum = new UIFieldDropdownEnum<BackgroundMode>("Background", BackgroundMode.None);
		uIFieldDropdownEnum.EnumValChanged = SetBackgroundMode;
		uIFieldDropdownEnum.SetValue(BackgroundMode.Checkerboard);
		uIFieldGroup.AddField(uIFieldDropdownEnum);
		UIFieldDropdownEnum<DisplayMaskMode> uIFieldDropdownEnum2 = new UIFieldDropdownEnum<DisplayMaskMode>("Display Mask", DisplayMaskMode.RGBA);
		uIFieldDropdownEnum2.EnumValChanged = SetDisplayMaskMode;
		uIFieldGroup.AddField(uIFieldDropdownEnum2);
		ZoomEdit = new UIFieldDropdown("Zoom", "100%", true, "Fill Horizontal", "Fill Vertical", "100%", "200%", "400%");
		ZoomEdit.DropdownChanged = SetZoom;
		ZoomEdit.SetValue("Fill Horizontal");
		uIFieldGroup.AddField(ZoomEdit);
		UIFieldNumEdit uIFieldNumEdit = new UIFieldNumEdit("Tiling", (decimal)Tiling, null, embedFieldName: false, 0);
		uIFieldNumEdit.SetMinMax(1m, 100m);
		uIFieldNumEdit.NumChanged = SetTiling;
		uIFieldGroup.AddField(uIFieldNumEdit);
	}

	public void SetTextureGen(TextureGen gen)
	{
		if (gen == null)
		{
			gen = new TextureGen("New Texture", 512, 512, 1);
		}
		TexGen = gen;
		NodeGraph.LoadApp(gen.Generator);
		WidthEdit.SetValue(gen.Width, raiseEvent: false);
		HeightEdit.SetValue(gen.Height, raiseEvent: false);
		CountEdit.SetValue(gen.Count, raiseEvent: false);
		SamplerEdit.SetValue(gen.Sampler, raiseEvent: false);
		GenMipsEdit.SetValue(gen.GenerateMips, raiseEvent: false);
		UIFieldArray outputsArray = Sidebar.OutputsArray;
		outputsArray.ItemCreateFunc = (int i) =>
		{
			TextureGenOutputDef[] outputDefs = gen.OutputDefs;
			if (i < outputDefs?.Length)
			{
				ref TextureGenOutputDef reference = ref outputDefs[i];
				return new UIFieldArrayTextEnum<TextureGenOutputType>(reference.Name, reference.Type);
			}
			return new UIFieldArrayTextEnum<TextureGenOutputType>($"Texture{i}", TextureGenOutputType.RGBA8);
		};
		outputsArray.OnItemEdited = (int i, UIControl item) =>
		{
			if (item is UIFieldArrayTextEnum<TextureGenOutputType> uIFieldArrayTextEnum)
			{
				TextureGenOutputDef[] outputDefs = gen.OutputDefs;
				if (outputDefs != null && i < outputDefs.Length && i >= 0)
				{
					ref TextureGenOutputDef reference = ref outputDefs[i];
					string text = uIFieldArrayTextEnum.Text;
					if (reference.Name != text)
					{
						gen.SetOutputName(i, text);
					}
					TextureGenOutputType enumVal = uIFieldArrayTextEnum.EnumVal;
					if (reference.Type != enumVal)
					{
						gen.SetOutputType(i, enumVal);
						GenerateTexture();
					}
				}
			}
		};
		outputsArray.OnArrayChanged = () =>
		{
			NodeGraph.EnsureAppOutputNodes();
		};
		outputsArray.ClearItems();
		outputsArray.SetItemCount(gen.OutputDefs?.Length ?? 0);
		GenerateTexture();
		UpdateZoom();
		UpdateWindowTitle();
	}

	public void GenerateTexture()
	{
		Task.Run(() =>
		{
			Texture[] texs = TexGen?.Generate();
			_ = TexGen?.Width;
			_ = TexGen?.Height;
			if (TexGenFile != null)
			{
				TexGenFile.TexArray = texs;
			}
			Canvas?.Invoke(() =>
			{
				TextureDragger.ClearChildren();
				if (texs != null)
				{
					int num = texs.Length;
					if (num != 0)
					{
						Vector2 currentTextureControlSize = GetCurrentTextureControlSize();
						UIControl[] array = new UIControl[num];
						for (int i = 0; i < num; i++)
						{
							Texture texture = texs[i];
							texture.ImmediateLoad = true;
							UIControl uIControl = new UIControl();
							uIControl.SetDesignSize(currentTextureControlSize.X, currentTextureControlSize.Y);
							uIControl.SetDesignPosition(0f, (currentTextureControlSize.Y + PreviewSpacing) * (float)i);
							uIControl.Texture = texture;
							uIControl.DrawBacking = texture != null;
							uIControl.TextureMode = UITextureMode.RGBA;
							uIControl.BackColour = new ColourF(0f, 0f, 0f, 0f);
							uIControl.TextureUVOffsetScale = new Vector4(0f, 0f, Tiling, Tiling);
							array[i] = uIControl;
							TextureDragger.Add(uIControl);
						}
						TextureControls = array;
					}
				}
			});
		});
	}

	public void SaveFile(bool saveAs)
	{
		if (saveAs || TexGenFile == null)
		{
			TexGenFile = new TextureGenFile();
			TexGenFile.FilePath = TexGen?.Name;
		}
		TexGenFile.TexGen = TexGen;
	}

	private void NodeGraph_OnGraphNameChanged(UIControl control)
	{
		UpdateWindowTitle();
	}

	private void NodeGraph_OnGraphChanged(UIControl control)
	{
		GenerateTexture();
	}

	private void SetWidth(decimal val)
	{
		TexGen.SetWidth((ushort)val);
		UpdateZoom();
		GenerateTexture();
	}

	private void SetHeight(decimal val)
	{
		TexGen.SetHeight((ushort)val);
		UpdateZoom();
		GenerateTexture();
	}

	private void SetCount(decimal val)
	{
		TexGen.SetOutputCount((ushort)val);
		Sidebar.OutputsArray.SetItemCount((TexGen?.OutputDefs?.Length).GetValueOrDefault());
		NodeGraph.EnsureAppOutputNodes();
		UpdateZoom();
		GenerateTexture();
	}

	private void SetGenMips(bool val)
	{
		TexGen.SetGenerateMips(val);
		GenerateTexture();
	}

	private void SetSampler(TextureSamplerPreset sampler)
	{
		TexGen.SetSampler(sampler);
		GenerateTexture();
	}

	private void SetBackgroundMode(BackgroundMode val)
	{
		if (val == BackgroundMode.None)
		{
			TextureBackground.DrawBacking = false;
			return;
		}
		TextureBackground.TextureMode = UITextureMode.None;
		switch (val)
		{
		case BackgroundMode.Black:
			TextureBackground.BackColour = ColourF.Black;
			break;
		case BackgroundMode.White:
			TextureBackground.BackColour = ColourF.White;
			break;
		case BackgroundMode.Gray:
			TextureBackground.BackColour = new ColourF(0.5f, 0.5f, 0.5f, 1f);
			break;
		case BackgroundMode.Checkerboard:
			if (TextureBackground.Texture == null)
			{
				TextureBackground.Texture = Texture.CreateChecker(4, 4, 4282664004u, 4284900966u);
			}
			TextureBackground.TextureMode = UITextureMode.RGBA;
			UpdateTextureBackground();
			break;
		}
		TextureBackground.DrawBacking = true;
	}

	private void SetDisplayMaskMode(DisplayMaskMode val)
	{
	}

	private void SetTiling(decimal val)
	{
		Tiling = (float)val;
		UpdateZoom();
	}

	private void SetZoom(string val)
	{
		if (val == "Fill Horizontal")
		{
			TextureDragger.SetDesignPosition(StartOffset.X, StartOffset.Y);
			CurrentZoom = -1f;
		}
		else if (val == "Fill Vertical")
		{
			CurrentZoom = 0f;
			TextureDragger.SetDesignPosition(StartOffset.X, StartOffset.Y);
		}
		else
		{
			if (val.EndsWith("%"))
			{
				val = val.Substring(0, val.Length - 1);
			}
			if (!float.TryParse(val, out var result))
			{
				CurrentZoom = 0f;
			}
			else
			{
				CurrentZoom = Math.Min(Math.Max(result, 0f), 5000f) * 0.01f;
			}
		}
		UpdateZoom();
	}

	private void UpdateZoom()
	{
		if (TextureSizebox == null || TextureDragger == null)
		{
			return;
		}
		Vector2 currentTextureControlSize = GetCurrentTextureControlSize();
		TextureDragger.SetSize(Vector3.Max(new Vector3(currentTextureControlSize, 0f), Vector3.Zero));
		UIControl[] textureControls = TextureControls;
		if (textureControls != null)
		{
			for (int i = 0; i < textureControls.Length; i++)
			{
				UIControl obj = textureControls[i];
				obj.SetDesignSize(currentTextureControlSize.X, currentTextureControlSize.Y);
				obj.SetDesignPosition(0f, (currentTextureControlSize.Y + PreviewSpacing) * (float)i);
				obj.TextureUVOffsetScale = new Vector4(0f, 0f, Tiling, Tiling);
			}
		}
	}

	private void UpdateTextureBackground()
	{
		if (TextureBackground != null)
		{
			Vector2 vector = TextureBackground.Size.XY() / 16f;
			TextureBackground.TextureUVOffsetScale = new Vector4(0f, 0f, vector.X, vector.Y);
		}
	}

	public void UpdateWindowTitle()
	{
		if (Parent?.Parent is UIWindow uIWindow)
		{
			string text = TexGen?.Name;
			if (!string.IsNullOrEmpty(text))
			{
				text += " - ";
			}
			uIWindow.SetTitle(text + "Texture Generator");
		}
	}

	private Vector2 GetCurrentTextureControlSize()
	{
		float num = (int)(TexGen?.Width ?? 0);
		float num2 = (int)(TexGen?.Height ?? 0);
		Vector3 size = TextureBackground.Size;
		float num3;
		float num4;
		if (CurrentZoom == 0f)
		{
			num3 = size.Y - StartOffset.Y;
			num4 = num3 * (num / num2);
		}
		else if (CurrentZoom < 0f)
		{
			num4 = size.X - StartOffset.X;
			num3 = num4 * (num2 / num);
		}
		else
		{
			num4 = num * CurrentZoom * Tiling;
			num3 = num2 * CurrentZoom * Tiling;
		}
		return new Vector2(num4, num3);
	}

	public override void AnchorChildren()
	{
		base.AnchorChildren();
		UpdateZoom();
		UpdateTextureBackground();
	}

	public override void Update()
	{
		base.Update();
		if (TextureDragging)
		{
			TextureDragger.SetPosition(new Vector3(DragBeginPos + GetClientMousePosition(), 0f));
		}
	}

	private void BuildButton_OnClick(UIControl control, int button)
	{
		GenerateTexture();
	}

	private void OpenCxtgButton_OnClick(UIControl control, int button)
	{
		Commands.TryExecuteTask("OpenFile", new string[2] { "", "Vanta Texture Generator|*.cxtg" }, (string result) =>
		{
			if (!string.IsNullOrEmpty(result) && File.Exists(result))
			{
				byte[] array = File.ReadAllBytes(result);
				if (array != null)
				{
					TextureGenFile tg = new TextureGenFile();
					tg.FilePath = result;
					tg.Load(array);
					Canvas.Invoke(() =>
					{
						TexGenFile = tg;
						SetTextureGen(tg.TexGen);
					});
				}
			}
		});
	}

	private void SaveCxtgButton_OnClick(UIControl control, int button)
	{
		Commands.TryExecuteTask("SaveFile", new string[3]
		{
			"",
			"Vanta Texture Generator|*.cxtg",
			TexGen?.Name ?? ""
		}, (string result) =>
		{
			if (!string.IsNullOrEmpty(result))
			{
				byte[] bytes = new TextureGenFile
				{
					TexGen = TexGen,
					FilePath = result
				}.Save();
				File.WriteAllBytes(result, bytes);
				if (TexGenFile != null)
				{
					TexGenFile.FilePath = result;
				}
			}
		});
	}

	private void SaveCxtpButton_OnClick(UIControl control, int button)
	{
		Texture[] texArr = TexGen?.Generate();
		Commands.TryExecuteTask("SaveFile", new string[3]
		{
			"",
			"Vanta Texture Pack|*.cxtp",
			TexGen?.Name ?? ""
		}, (string result) =>
		{
			if (!string.IsNullOrEmpty(result))
			{
				TextureGenFile textureGenFile = new TextureGenFile
				{
					TexGen = TexGen,
					FilePath = result,
					TexArray = texArr
				};
				textureGenFile.BuildDict(textureGenFile.TexArray);
				byte[] bytes = new TexturePackFile(textureGenFile).Save();
				File.WriteAllBytes(result, bytes);
			}
		});
	}

	private void SaveDdsButton_OnClick(UIControl control, int button)
	{
		Texture[] array = TexGen?.Generate();
		if (array == null)
		{
			return;
		}
		Texture[] array2 = array;
		foreach (Texture tex in array2)
		{
			if (tex == null)
			{
				continue;
			}
			string text = tex.Name?.Replace(" : ", "_").Replace(":", "") ?? "";
			Commands.TryExecuteTask("SaveFile", new string[3] { "", "DDS File|*.dds", text }, (string result) =>
			{
				if (!string.IsNullOrEmpty(result))
				{
					byte[] bytes = new DDSFile
					{
						DDSTexture = tex
					}.Save();
					File.WriteAllBytes(result, bytes);
				}
			});
		}
	}

	private void TextureSizebox_OnUserResized(UIControl control)
	{
		Vector3 vector = new Vector3(TextureSizebox.Size.X, 0f, 0f);
		NodeGraph.SetDesignSize(Parent.DesignSize - vector);
		NodeGraph.SetDesignPosition(vector);
		AnchorChildren();
	}

	private void TextureBackground_OnScroll(UIControl control, float value)
	{
		Vector2 currentTextureControlSize = GetCurrentTextureControlSize();
		float num = CurrentZoom;
		if (num == 0f)
		{
			num = currentTextureControlSize.Y / Tiling / (float)(int)(TexGen?.Height ?? 1);
		}
		else if (num < 0f)
		{
			num = currentTextureControlSize.X / Tiling / (float)(int)(TexGen?.Width ?? 1);
		}
		float num2 = num;
		if (value > 0f)
		{
			num *= 1.1f;
		}
		else if (value < 0f)
		{
			num /= 1.1f;
		}
		Vector2 vector = TextureDragger.Position.XY();
		Vector2 vector2 = TextureDragger.GetClientMousePosition() / num2 * (num - num2);
		Vector2 value2 = vector - vector2;
		DragBeginPos -= vector2;
		TextureDragger.SetPosition(new Vector3(value2, 0f));
		CurrentZoom = num;
		UpdateZoom();
		string val = $"{MathF.Round(num * 100f)}%";
		ZoomEdit.SetValue(val, raiseEvent: false);
	}

	private void TextureBackground_OnMouseDown(UIControl control, int button, int clicks)
	{
		DragBeginPos = TextureDragger.Position.XY() - GetClientMousePosition();
		TextureDragging = true;
	}

	private void TextureBackground_OnMouseUp(UIControl control, int button, int clicks)
	{
		TextureDragging = false;
	}
}
