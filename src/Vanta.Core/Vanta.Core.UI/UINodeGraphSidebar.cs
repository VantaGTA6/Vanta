using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UINodeGraphSidebar : UISidebar
{
	public class InputItemField : UIFieldArrayTextEnum<BaseFieldType>
	{
		public InputItemField(string textVal, BaseFieldType enumVal)
			: base(textVal, enumVal)
		{
		}
	}

	public class OutputItemField : UIFieldArrayTextEnum<BaseFieldType>
	{
		public int Register;

		public OutputItemField(string textVal, BaseFieldType enumVal, int register)
			: base(textVal, enumVal)
		{
			Register = register;
		}
	}

	public UINodeGraph Graph;

	public UISidebarPage DefinitionPage;

	public UIFieldGroup ConfigurationGroup;

	public UIFieldGroup InputsGroup;

	public UIFieldArray InputsArray;

	public UIFieldGroup OutputsGroup;

	public UIFieldArray OutputsArray;

	public UISidebarPage CodePage;

	public UIFieldGroup CodeGroup;

	public UISidebarPage ViewPage;

	public UIFieldGroup ViewGroup;

	public UIFieldTextEdit AppNameEdit;

	public UIFieldTextEdit AppCodeEdit;

	public UIFieldButtons AppCodeButtons;

	public UIButton AppCodeUpdateButton;

	public UINodeGraphSidebar(UINodeGraph graph)
	{
		Graph = graph;
		SidebarRightMargin = 5f;
		InitSidebar(graph, closeButton: false, loadSizeState: false);
		SetVisible(visible: true);
		BackColour = new ColourF(0.1f, 0.1f, 0.1f, 0.8f);
		GradColourX = new ColourF(0f, 0f, 0f, 0.1f);
		DefinitionPage = AddPage("Definition", 0);
		ConfigurationGroup = DefinitionPage.AddFieldGroup("NodeGraphConfiguration", "Configuration");
		AppNameEdit = new UIFieldTextEdit("Name", "New Graph");
		AppNameEdit.TextChanged = SetAppName;
		ConfigurationGroup.AddField(AppNameEdit);
		InputsGroup = DefinitionPage.AddFieldGroup("NodeGraphInputs", "Inputs");
		InputsArray = new UIFieldArray();
		InputsGroup.AddField(InputsArray);
		OutputsGroup = DefinitionPage.AddFieldGroup("NodeGraphOutputs", "Outputs");
		OutputsArray = new UIFieldArray();
		OutputsGroup.AddField(OutputsArray);
		CodePage = AddPage("Code", 10);
		CodeGroup = CodePage.AddFieldGroup("NodeGraphCode", "Source Code");
		AppCodeButtons = new UIFieldButtons();
		CodeGroup.AddField(AppCodeButtons);
		AppCodeUpdateButton = AppCodeButtons.AddButton("Update Code", 5f, 100f);
		AppCodeUpdateButton.TextAutoEllipsis = false;
		AppCodeUpdateButton.ToolTipText = "Generate code from the current graph";
		AppCodeUpdateButton.OnClick += AppCodeUpdateButton_OnClick;
		AppCodeEdit = new UIFieldTextEdit("", "", multiline: true);
		AppCodeEdit.SetMultilineAutoExpand();
		CodeGroup.AddField(AppCodeEdit);
		ViewPage = AddPage("View", 100);
		ViewGroup = ViewPage.AddFieldGroup("NodeGraphView", "Graph");
		ViewGroup.AddField(new UIField("[ WORK IN PROGRESS ]", textOnly: true));
	}

	protected void SetAppName(string val)
	{
		NodeApp app = Graph.App;
		if (app != null)
		{
			app.Name = val;
		}
		Graph.AfterGraphNameChanged();
	}

	public void LoadApp(NodeApp app)
	{
		AppNameEdit.SetValue(app?.Name, raiseEvent: false);
		AppCodeEdit.SetValue(app?.GetCode(), raiseEvent: false);
		LoadAppInputs(app);
		LoadAppOutputs(app);
	}

	public void LoadAppInputs(NodeApp app)
	{
		InputsArray.ItemCreateFunc = (int i) =>
		{
			NodeAppInputDef[] array = app?.InputDefs;
			if (i < array?.Length)
			{
				ref NodeAppInputDef reference = ref array[i];
				return new InputItemField(reference.Name, reference.Type);
			}
			return new InputItemField($"Input{i}", BaseFieldType.Vector4);
		};
		InputsArray.OnArrayChanged = () =>
		{
			if (app != null)
			{
				List<UIControl> itemControls = InputsArray.ItemControls;
				int count = itemControls.Count;
				NodeAppInputDef[] array = ((count > 0) ? new NodeAppInputDef[count] : null);
				for (int i = 0; i < count; i++)
				{
					InputItemField inputItemField = itemControls[i] as InputItemField;
					array[i] = new NodeAppInputDef
					{
						Name = (inputItemField?.Text ?? $"Input{i}"),
						Type = (inputItemField?.EnumVal ?? BaseFieldType.Vector4)
					};
				}
				lock (app)
				{
					app.InputDefs = array;
				}
				Graph.UpdateAppInputsDict();
				Graph.AfterGraphChanged();
			}
		};
		InputsArray.ClearItems();
		InputsArray.SetItemCount((app?.InputDefs?.Length).GetValueOrDefault());
	}

	public void LoadAppOutputs(NodeApp app)
	{
		OutputsArray.ItemCreateFunc = (int i) =>
		{
			NodeAppOutputDef[] array = app?.OutputDefs;
			if (i < array?.Length)
			{
				ref NodeAppOutputDef reference = ref array[i];
				return new OutputItemField(reference.Name, reference.Type, reference.Register);
			}
			return new OutputItemField($"Output{i}", BaseFieldType.Vector4, 0);
		};
		OutputsArray.OnArrayChanged = () =>
		{
			if (app != null)
			{
				List<UIControl> itemControls = OutputsArray.ItemControls;
				int count = itemControls.Count;
				NodeAppOutputDef[] array = ((count > 0) ? new NodeAppOutputDef[count] : null);
				for (int i = 0; i < count; i++)
				{
					OutputItemField outputItemField = itemControls[i] as OutputItemField;
					array[i] = new NodeAppOutputDef
					{
						Name = (outputItemField?.Text ?? $"Output{i}"),
						Type = (outputItemField?.EnumVal ?? BaseFieldType.Vector4),
						Register = (outputItemField?.Register ?? 0)
					};
				}
				lock (app)
				{
					app.OutputDefs = array;
				}
				Graph.EnsureAppOutputNodes();
				Graph.AfterGraphChanged();
			}
		};
		OutputsArray.ClearItems();
		OutputsArray.SetItemCount((app?.OutputDefs?.Length).GetValueOrDefault());
	}

	private void AppCodeUpdateButton_OnClick(UIControl control, int button)
	{
		Graph.BuildApp();
		string val = Graph.App?.GetCode();
		AppCodeEdit.SetValue(val, raiseEvent: false);
	}
}
