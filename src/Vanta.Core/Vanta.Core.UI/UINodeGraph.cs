using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UINodeGraph : UIScrollbox
{
	public UINodeGraphSidebar Sidebar;

	public int GridSize = 20;

	public HashSet<UINode> Nodes = new HashSet<UINode>();

	public HashSet<UINodeConnection> Connections = new HashSet<UINodeConnection>();

	public NodeApp App;

	public UINode[] AppNodes;

	public Dictionary<string, int> AppInputs = new Dictionary<string, int>();

	public NodeAppOpDef[] OpDefs;

	public Dictionary<BaseFieldType, NodeAppParamTypeDef> ParamTypesDict = new Dictionary<BaseFieldType, NodeAppParamTypeDef>();

	public UIMarquee SelectionMarquee = new UIMarquee();

	public HashSet<UINode> SelectedNodes = new HashSet<UINode>();

	public ColourF SelectionHighlightColour = new ColourF(1f, 0.5f, 0f, 1f);

	public UINode DragNode;

	public Vector2 DragNodeStartPos;

	public Vector2 DragMousePos;

	public bool DragMouseMoved;

	public UINodeSocket DragSocket;

	public UINodeSocket DragSocketTarget;

	public UINodeConnection DragConnectionPreview = new UINodeConnection(null, null)
	{
		Visible = false
	};

	public UINodeGraphConnectHint DragConnectHint = new UINodeGraphConnectHint();

	public UINodeGraphAddPopup AddPopup;

	public UINodeGraphNodePopup NodePopup;

	public UINodeGraphSocketPopup SocketPopup;

	public Stack<UINodeGraphUndoStep> UndoStack = new Stack<UINodeGraphUndoStep>();

	public Stack<UINodeGraphUndoStep> RedoStack = new Stack<UINodeGraphUndoStep>();

	public float[] ZoomLevels = new float[6] { 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f };

	public float Zoom = 1f;

	public float ZoomTarget = 1f;

	public Action<bool> SaveAction;

	public event UIControlEventHandler OnGraphChanged;

	public event UIControlEventHandler OnGraphNameChanged;

	public UINodeGraph(bool useSidebar = true)
		: base(vertical: true, horizontal: true)
	{
		NeedsUpdate = true;
		NeedsRenderSync = true;
		CaptureKeyStrokes = true;
		ScrollDragEnabled = true;
		ScrollDragNoLimit = true;
		ScrollDragMouseButton = 1;
		ScrollWheelEnabled = false;
		ContentUseDesignLayouts = false;
		AddContent(DragConnectionPreview);
		Add(SelectionMarquee);
		if (useSidebar)
		{
			Sidebar = new UINodeGraphSidebar(this);
		}
		AddPopup = new UINodeGraphAddPopup(this);
		Add(AddPopup);
		NodePopup = new UINodeGraphNodePopup(this);
		Add(NodePopup);
		SocketPopup = new UINodeGraphSocketPopup(this);
		Add(SocketPopup);
		LoadOpDefs();
		LoadParamTypes();
	}

	private void LoadOpDefs()
	{
		OpDefs = NodeAppOpDefs.BaseDefs;
		AddPopup.LoadOpDefs();
	}

	private void LoadParamTypes()
	{
		NodeAppParamTypeDef[] baseTypes = NodeAppParamTypes.BaseTypes;
		ParamTypesDict.Clear();
		NodeAppParamTypeDef[] array = baseTypes;
		for (int i = 0; i < array.Length; i++)
		{
			NodeAppParamTypeDef value = array[i];
			ParamTypesDict[value.Type] = value;
		}
	}

	public void EnsureApp()
	{
		if (App == null)
		{
			App = new NodeApp();
		}
	}

	public void LoadApp(NodeApp app, bool autoArrange = true)
	{
		App = app;
		ClearNodes();
		LoadOpDefs();
		UpdateAppInputsDict();
		Sidebar?.LoadApp(app);
		NodeAppOp[] array = app?.Operations;
		UINode[] array2 = new UINode[array?.Length ?? 0];
		if (array != null)
		{
			for (int i = 0; i < array.Length; i++)
			{
				ref NodeAppOp reference = ref array[i];
				UINode uINode = new UINode(NodeAppOpDefs.GetOpDef(reference.Type), useDefaults: false);
				int num = Math.Min(reference.Inputs?.Length ?? 0, uINode.InputSockets?.Length ?? 0);
				for (int j = 0; j < num; j++)
				{
					ref NodeAppOpInput reference2 = ref reference.Inputs[j];
					UINodeSocket uINodeSocket = uINode.InputSockets[j];
					if (uINodeSocket == null)
					{
						continue;
					}
					int index = reference2.Index;
					switch (reference2.Source)
					{
					case NodeAppOpInputSource.Constant:
						uINodeSocket.SetInputConnection(null, reference2.GetConstString());
						break;
					case NodeAppOpInputSource.Register:
						if (index >= 0 && index < array.Length && index < i)
						{
							UINodeSocket source = array2[index]?.GetOutputSocket(0);
							CreateConnection(source, uINodeSocket, canUndo: false);
						}
						break;
					case NodeAppOpInputSource.Input:
						uINodeSocket.SetInputConnection(null, app.GetInputName(index));
						break;
					}
				}
				uINode.ArrangeUI();
				array2[i] = uINode;
				AddNode(uINode, select: false);
			}
		}
		NodeAppOutputDef[] array3 = app?.OutputDefs;
		if (array3 != null)
		{
			for (int k = 0; k < array3.Length; k++)
			{
				ref NodeAppOutputDef reference3 = ref array3[k];
				int register = reference3.Register;
				UINode uINode2 = new UINode(in reference3);
				UINodeSocket inputSocket = uINode2.GetInputSocket(0);
				if (register >= 0 && register < array2.Length)
				{
					UINodeSocket source2 = array2[register]?.GetOutputSocket(0);
					CreateConnection(source2, inputSocket, canUndo: false);
				}
				AddNode(uINode2, select: false);
			}
		}
		AppNodes = array2;
		if (autoArrange)
		{
			AutoArrangeNodes();
		}
	}

	public void AutoArrangeNodes()
	{
		if (Nodes.Count == 0)
		{
			return;
		}
		Vector2 vector = new Vector2(40f);
		Vector2 vector2 = new Vector2(140f, 120f);
		List<UINode> list = new List<UINode>();
		foreach (UINode node in Nodes)
		{
			if (node != null && !node.HasOutputConnection)
			{
				list.Add(node);
			}
		}
		if (list.Count == 0)
		{
			list.Add(Nodes.Last());
		}
		int nrows = 0;
		int maxx = 0;
		List<int> rowmins = new List<int>();
		List<UINode> row = new List<UINode>();
		HashSet<UINode> processed = new HashSet<UINode>();
		Stack<(UINode, int)> layoutStack = new Stack<(UINode, int)>();
		foreach (UINode item in list)
		{
			layoutRow(item, 0);
			(UINode, int) result;
			while (layoutStack.TryPop(out result))
			{
				layoutRow(result.Item1, result.Item2);
			}
		}
		foreach (UINode node2 in Nodes)
		{
			if (node2 != null)
			{
				Vector3 position = node2.Position;
				SetNodePosition(node2, vector + new Vector2(((float)maxx - position.X) * vector2.X, position.Y * vector2.Y));
			}
		}
		foreach (UINodeConnection connection in Connections)
		{
			connection.UpdateConnectionLine();
		}
		void layoutRow(UINode node, int xoff)
		{
			row.Clear();
			int num = nrows;
			int num2 = xoff;
			while (node != null && !processed.Contains(node))
			{
				processed.Add(node);
				node.SetDesignPosition(num2, num);
				maxx = Math.Max(maxx, num2);
				num2++;
				row.Add(node);
				UINodeSocket[] inputSockets = node.InputSockets;
				if (inputSockets == null || inputSockets.Length == 0)
				{
					break;
				}
				UINode uINode = null;
				UINodeSocket[] array = inputSockets;
				for (int i = 0; i < array.Length; i++)
				{
					UINode uINode2 = array[i]?.InputConnection?.Source?.Node;
					if (uINode2 != null)
					{
						if (uINode == null)
						{
							uINode = uINode2;
						}
						else
						{
							layoutStack.Push((uINode2, num2));
						}
					}
				}
				node = uINode;
			}
			if (row.Count != 0)
			{
				if (rowmins.Count > 0)
				{
					int index = rowmins.Count - 1;
					if (rowmins[index] >= num2)
					{
						rowmins[index] = xoff;
						{
							foreach (UINode item2 in row)
							{
								item2.SetDesignPosition(item2.DesignPosition.X, num - 1);
							}
							return;
						}
					}
				}
				nrows++;
				rowmins.Add(xoff);
			}
		}
	}

	public void EnsureAppOutputNodes()
	{
		List<UINode> list = new List<UINode>();
		List<UINode> list2 = new List<UINode>();
		List<UINode> list3 = new List<UINode>();
		Vector2 pos = Vector2.Zero;
		foreach (UINode node in Nodes)
		{
			if (node != null && node.IsOutputNode)
			{
				list3.Add(node);
				pos = node.DesignPosition.XY();
			}
		}
		int count = list3.Count;
		NodeAppOutputDef[] array = App?.OutputDefs;
		int num = array?.Length ?? 0;
		int num2 = Math.Max(count, num);
		for (int i = 0; i < num2; i++)
		{
			if (i >= num)
			{
				list.Add(list3[i]);
			}
			else if (i >= count)
			{
				ref NodeAppOutputDef reference = ref array[i];
				UINode uINode = new UINode(in reference);
				pos.Y += 120f;
				SetNodePosition(uINode, in pos);
				list2.Add(uINode);
				if (AppNodes != null && reference.Register < AppNodes.Length && reference.Register >= 0)
				{
					UINodeSocket source = AppNodes[reference.Register]?.GetOutputSocket(0);
					UINodeSocket dest = uINode?.GetInputSocket(0);
					CreateConnection(source, dest, canUndo: false);
				}
			}
			else
			{
				UINode uINode2 = list3[i];
				NodeAppOutputDef nodeAppOutputDef = array[i];
				uINode2.Title = nodeAppOutputDef.Name;
				UINodeSocket inputSocket = uINode2.GetInputSocket(0);
				if (inputSocket != null)
				{
					inputSocket.Type = nodeAppOutputDef.Type;
					inputSocket.UpdateColours();
				}
			}
		}
		if (list.Count > 0)
		{
			RemoveNodes(list.ToArray());
		}
		if (list2.Count > 0)
		{
			AddNodes(list2.ToArray());
		}
	}

	public bool ValidateGraph()
	{
		return true;
	}

	public void BuildApp()
	{
		if (!ValidateGraph())
		{
			return;
		}
		EnsureApp();
		UpdateAppInputsDict();
		List<UINode> list = new List<UINode>();
		Dictionary<string, UINode> dictionary = new Dictionary<string, UINode>();
		foreach (UINode node in Nodes)
		{
			if (node != null)
			{
				if (!node.HasOutputConnection)
				{
					list.Add(node);
				}
				if (node.IsOutputNode)
				{
					dictionary[node.Title] = node;
				}
			}
		}
		List<UINode> list2 = new List<UINode>();
		Dictionary<UINode, int> dictionary2 = new Dictionary<UINode, int>();
		foreach (UINode item in list)
		{
			BuildGatherNodes(item, list2, dictionary2);
		}
		NodeAppOp[] array = new NodeAppOp[list2.Count];
		for (int i = 0; i < list2.Count; i++)
		{
			UINode uINode = list2[i];
			NodeAppOpDef opDef = uINode.OpDef;
			ref NodeAppOp reference = ref array[i];
			reference.Name = null;
			reference.Type = opDef.Type;
			reference.OutputType = ((opDef.Output.Type == BaseFieldType.None) ? uINode.GetOutputType() : opDef.Output.Type);
			reference.OutputRegister = i;
			reference.Inputs = opDef.CreateOpInputs();
			NodeAppOpInput[] inputs = reference.Inputs;
			if (inputs == null)
			{
				continue;
			}
			UINodeSocket[] inputSockets = uINode.InputSockets;
			int num = inputSockets?.Length ?? 0;
			for (int j = 0; j < inputs.Length; j++)
			{
				ref NodeAppOpInput reference2 = ref inputs[j];
				reference2.Source = NodeAppOpInputSource.Constant;
				if (j >= num)
				{
					continue;
				}
				UINodeSocket uINodeSocket = inputSockets[j];
				if (uINodeSocket == null)
				{
					continue;
				}
				if (reference2.Type == BaseFieldType.None)
				{
					reference2.Type = uINodeSocket.Type;
				}
				UINode uINode2 = uINodeSocket.InputConnection?.Source?.Node;
				if (uINode2 != null)
				{
					dictionary2.TryGetValue(uINode2, out var value);
					reference2.Source = NodeAppOpInputSource.Register;
					reference2.Index = value;
					if (value < i)
					{
					}
				}
				else
				{
					string constString = uINodeSocket.ConstString;
					if (AppInputs.TryGetValue(constString, out var value2))
					{
						reference2.Source = NodeAppOpInputSource.Input;
						reference2.Index = value2;
					}
					else
					{
						reference2.SetConstString(constString);
					}
				}
			}
		}
		lock (App)
		{
			AppNodes = list2.ToArray();
			App.Operations = array;
			NodeAppOutputDef[] outputDefs = App.OutputDefs;
			if (outputDefs == null)
			{
				return;
			}
			for (int k = 0; k < outputDefs.Length; k++)
			{
				ref NodeAppOutputDef reference3 = ref outputDefs[k];
				dictionary.TryGetValue(reference3.Name, out var value3);
				UINode uINode3 = value3?.GetInputSocket(0)?.InputConnection?.Source?.Node;
				if (uINode3 != null && dictionary2.TryGetValue(uINode3, out var value4))
				{
					reference3.Register = value4;
				}
				else
				{
					reference3.Register = 0;
				}
			}
		}
	}

	private void BuildGatherNodes(UINode node, List<UINode> nodelist, Dictionary<UINode, int> nodedict)
	{
		if (node == null || nodedict.ContainsKey(node))
		{
			return;
		}
		UINodeSocket[] inputSockets = node.InputSockets;
		if (inputSockets != null)
		{
			UINodeSocket[] array = inputSockets;
			for (int i = 0; i < array.Length; i++)
			{
				UINode uINode = array[i]?.InputConnection?.Source?.Node;
				if (uINode != null)
				{
					BuildGatherNodes(uINode, nodelist, nodedict);
				}
			}
		}
		if (!nodedict.ContainsKey(node) && !node.IsOutputNode)
		{
			nodedict[node] = nodelist.Count;
			nodelist.Add(node);
		}
	}

	public void UpdateAppInputsDict()
	{
		AppInputs.Clear();
		NodeAppInputDef[] array = App?.InputDefs;
		if (array == null)
		{
			return;
		}
		for (int i = 0; i < array.Length; i++)
		{
			ref NodeAppInputDef reference = ref array[i];
			if (reference.Name != null)
			{
				AppInputs[reference.Name] = i;
			}
		}
	}

	public string GetGraphCode(IEnumerable<UINode> nodes = null)
	{
		if (nodes == null)
		{
			nodes = Nodes;
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("VantaNodeGraph");
		List<UINode> list = new List<UINode>();
		Dictionary<UINode, int> dictionary = new Dictionary<UINode, int>();
		HashSet<UINodeConnection> hashSet = new HashSet<UINodeConnection>();
		foreach (UINode node in nodes)
		{
			if (node == null || dictionary.ContainsKey(node))
			{
				continue;
			}
			dictionary[node] = list.Count;
			list.Add(node);
			UINodeSocket[] inputSockets;
			if (node.InputSockets != null)
			{
				inputSockets = node.InputSockets;
				foreach (UINodeSocket uINodeSocket in inputSockets)
				{
					if (uINodeSocket != null && uINodeSocket.InputConnection != null)
					{
						hashSet.Add(uINodeSocket.InputConnection);
					}
				}
			}
			if (node.OutputSockets == null)
			{
				continue;
			}
			inputSockets = node.OutputSockets;
			foreach (UINodeSocket uINodeSocket2 in inputSockets)
			{
				if (uINodeSocket2 == null || uINodeSocket2.OutputConnections == null)
				{
					continue;
				}
				UINodeConnection[] outputConnections = uINodeSocket2.OutputConnections;
				foreach (UINodeConnection uINodeConnection in outputConnections)
				{
					if (uINodeConnection != null)
					{
						hashSet.Add(uINodeConnection);
					}
				}
			}
		}
		for (int k = 0; k < list.Count; k++)
		{
			UINode uINode = list[k];
			string value = (uINode.IsOutputNode ? ("Output:" + uINode.Title) : uINode.OpDef.Type.ToString());
			Vector3 designPosition = uINode.DesignPosition;
			string value2 = FloatUtil.ToString(designPosition.X);
			string value3 = FloatUtil.ToString(designPosition.Y);
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 4, stringBuilder2);
			handler.AppendLiteral("Node ");
			handler.AppendFormatted(k);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(value2);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(value3);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(value);
			stringBuilder3.AppendLine(ref handler);
			if (uINode.InputSockets == null)
			{
				continue;
			}
			for (int l = 0; l < uINode.InputSockets.Length; l++)
			{
				UINodeSocket uINodeSocket3 = uINode.InputSockets[l];
				if (uINodeSocket3 != null)
				{
					string constString = uINodeSocket3.ConstString;
					if (!string.IsNullOrEmpty(constString))
					{
						stringBuilder2 = stringBuilder;
						StringBuilder stringBuilder4 = stringBuilder2;
						handler = new StringBuilder.AppendInterpolatedStringHandler(7, 2, stringBuilder2);
						handler.AppendLiteral("Input ");
						handler.AppendFormatted(l);
						handler.AppendLiteral(" ");
						handler.AppendFormatted(constString);
						stringBuilder4.AppendLine(ref handler);
					}
				}
			}
		}
		foreach (UINodeConnection item in hashSet)
		{
			UINode uINode2 = item.Source?.Node;
			if (uINode2 == null)
			{
				continue;
			}
			UINode uINode3 = item.Destination?.Node;
			if (uINode3 == null || !dictionary.TryGetValue(uINode2, out var value4) || !dictionary.TryGetValue(uINode3, out var value5))
			{
				continue;
			}
			int outputSocketIndex = uINode2.GetOutputSocketIndex(item.Source);
			if (outputSocketIndex >= 0)
			{
				int inputSocketIndex = uINode3.GetInputSocketIndex(item.Destination);
				if (inputSocketIndex >= 0)
				{
					StringBuilder stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder5 = stringBuilder2;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(14, 4, stringBuilder2);
					handler.AppendLiteral("Connection ");
					handler.AppendFormatted(value4);
					handler.AppendLiteral(":");
					handler.AppendFormatted(outputSocketIndex);
					handler.AppendLiteral(" ");
					handler.AppendFormatted(value5);
					handler.AppendLiteral(":");
					handler.AppendFormatted(inputSocketIndex);
					stringBuilder5.AppendLine(ref handler);
				}
			}
		}
		return stringBuilder.ToString();
	}

	public void ParseGraphCode(string code, bool paste = false, bool duplicate = false)
	{
		bool flag = !(paste | duplicate);
		if (flag)
		{
			ClearNodes();
		}
		try
		{
			if (string.IsNullOrEmpty(code))
			{
				return;
			}
			string[] array = code.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (array == null || array.Length == 0 || array[0] != "VantaNodeGraph")
			{
				return;
			}
			Dictionary<int, UINode> dictionary = new Dictionary<int, UINode>();
			Dictionary<UINode, Vector2> dictionary2 = new Dictionary<UINode, Vector2>();
			UINode uINode = null;
			List<UINodeConnection> list = new List<UINodeConnection>();
			for (int i = 1; i < array.Length; i++)
			{
				string text = array[i];
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				string[] array2 = text.Split(' ');
				if (array2 == null || array2.Length == 0)
				{
					continue;
				}
				switch (array2[0])
				{
				case "Node":
				{
					uINode = null;
					if (array2.Length < 5 || !int.TryParse(array2[1], out var result5))
					{
						break;
					}
					float x = FloatUtil.Parse(array2[2]);
					float y = FloatUtil.Parse(array2[3]);
					string text2 = array2[4];
					if (string.IsNullOrEmpty(text2))
					{
						break;
					}
					if (text2.StartsWith("Output:"))
					{
						if (!flag)
						{
							break;
						}
						NodeAppOutputDef[] array5 = App?.OutputDefs;
						if (array5 == null)
						{
							break;
						}
						int num = text.IndexOf(text2);
						if (num < 0)
						{
							break;
						}
						num += 7;
						if (num >= text.Length)
						{
							break;
						}
						string text3 = text.Substring(num);
						NodeAppOutputDef[] array6 = array5;
						for (int j = 0; j < array6.Length; j++)
						{
							NodeAppOutputDef output = array6[j];
							if (output.Name == text3)
							{
								uINode = new UINode(in output);
								break;
							}
						}
					}
					else
					{
						if (!Enum.TryParse<NodeAppOpType>(text2, out var result6))
						{
							break;
						}
						uINode = new UINode(NodeAppOpDefs.GetOpDef(result6), useDefaults: false);
					}
					if (uINode != null)
					{
						dictionary[result5] = uINode;
						dictionary2[uINode] = new Vector2(x, y);
					}
					break;
				}
				case "Input":
				{
					if (uINode == null || array2.Length < 2 || !int.TryParse(array2[1], out var result7))
					{
						break;
					}
					UINodeSocket inputSocket2 = uINode.GetInputSocket(result7);
					if (inputSocket2 != null)
					{
						int num2 = text.IndexOf(' ', 6);
						if (num2 > 6 && num2 < text.Length)
						{
							string constText = text.Substring(num2 + 1);
							inputSocket2.SetInputConnection(null, constText);
						}
					}
					break;
				}
				case "Connection":
				{
					if (array2.Length < 3)
					{
						break;
					}
					string[] array3 = array2[1]?.Split(':');
					string[] array4 = array2[2]?.Split(':');
					if (array3 != null && array4 != null && array3.Length == 2 && array4.Length == 2 && int.TryParse(array3[0], out var result) && int.TryParse(array3[1], out var result2) && int.TryParse(array4[0], out var result3) && int.TryParse(array4[1], out var result4) && dictionary.TryGetValue(result, out var value) && dictionary.TryGetValue(result3, out var value2) && value != null && value2 != null)
					{
						UINodeSocket outputSocket = value.GetOutputSocket(result2);
						UINodeSocket inputSocket = value2.GetInputSocket(result4);
						if (outputSocket != null && inputSocket != null)
						{
							UINodeConnection item = CreateConnection(outputSocket, inputSocket, canUndo: false);
							list.Add(item);
						}
					}
					break;
				}
				}
			}
			if (dictionary.Count == 0)
			{
				return;
			}
			Vector2 zero = Vector2.Zero;
			Vector2 value3 = new Vector2(float.MaxValue);
			Vector2 value4 = new Vector2(float.MinValue);
			foreach (KeyValuePair<UINode, Vector2> item2 in dictionary2)
			{
				zero += item2.Value / dictionary2.Count;
				value3 = Vector2.Min(value3, item2.Value);
				value4 = Vector2.Max(value4, item2.Value);
			}
			Vector2 vector = Vector2.Zero;
			if (paste)
			{
				vector = GetGraphPosition(in Canvas.MousePosition) - zero;
			}
			else if (duplicate)
			{
				vector.Y = value4.Y - value3.Y + 120f;
			}
			foreach (KeyValuePair<UINode, Vector2> item3 in dictionary2)
			{
				Vector2 pos = (item3.Value + vector).QuantizeRound(GridSize);
				SetNodePosition(item3.Key, in pos);
			}
			foreach (UINodeConnection item4 in list)
			{
				item4.UpdateConnectionLine();
			}
			UINode[] nodes = dictionary.Values.ToArray();
			AddNodes(nodes);
			SelectNodes(nodes);
			if (!flag)
			{
				AddUndoCapture(nodes, (list.Count > 0) ? list.ToArray() : null);
			}
		}
		finally
		{
			if (flag)
			{
				EnsureAppOutputNodes();
			}
			AfterGraphChanged();
		}
	}

	public Vector2 GetGraphPosition(in Vector2 canvasPos)
	{
		return GetContentPosition(GetClientPosition(in canvasPos)) / Zoom;
	}

	public void SetNodePosition(UINode node, in Vector2 pos)
	{
		if (node != null)
		{
			node.SetDesignPosition(pos.X, pos.Y);
			node.SetPosition(new Vector3(pos * Zoom, node.Position.Z));
		}
	}

	public void SetZoom(float zoom)
	{
		ZoomTarget = zoom;
	}

	private void UpdateZoom()
	{
		Vector2 graphPosition = GetGraphPosition(Canvas?.MousePosition ?? (Size.XY() * 0.5f));
		float zoom = Zoom;
		Zoom = ZoomTarget;
		foreach (UINode node in Nodes)
		{
			if (node != null)
			{
				SetNodePosition(node, node.DesignPosition.XY());
				node.SetZoom(Zoom);
			}
		}
		ContentArea.ResizeToFitChildren(useDesignLayouts: false);
		Vector2 vector = graphPosition * (Zoom - zoom);
		Vector2 p = ContentArea.DesignPosition.XY() - vector;
		UpdateContentPosition(p, dontAnimate: true);
		UpdateScrollBarsFromContentPosition();
	}

	public void ClearNodes()
	{
		Nodes.Clear();
		Connections.Clear();
		ClearContent();
		AddContent(DragConnectionPreview);
	}

	public UINode CreateNode(string typeName, Vector2 position, bool select, bool canUndo, UINodeSocket connectSocket, bool connectMove)
	{
		if (!Enum.TryParse<NodeAppOpType>(typeName, out var result))
		{
			return null;
		}
		NodeAppOpDef opdef = NodeAppOpDefs.GetOpDef(result);
		if (opdef.Type == NodeAppOpType.None)
		{
			return null;
		}
		UINode uINode = new UINode(in opdef);
		UINodeSocket uINodeSocket = null;
		if (connectSocket != null)
		{
			connectSocket.UpdateConnectionLines();
			connectSocket.UpdateTexture();
			bool flag = (connectMove ? connectSocket.IsInput : connectSocket.IsOutput);
			BaseFieldType type = connectSocket.Type;
			if (flag)
			{
				int num = opdef.CompatibleInput(type);
				if (num >= 0 && num < uINode.InputSockets?.Length)
				{
					uINodeSocket = uINode.InputSockets[num];
				}
			}
			else if (opdef.CompatibleOutput(type))
			{
				UINodeSocket[] outputSockets = uINode.OutputSockets;
				if (outputSockets != null && outputSockets.Length != 0)
				{
					uINodeSocket = uINode.OutputSockets[0];
				}
			}
			if (uINodeSocket != null)
			{
				position -= uINodeSocket.ConnectionPoint;
			}
		}
		SetNodePosition(uINode, position.QuantizeRound(GridSize));
		AddNode(uINode, select);
		if (canUndo)
		{
			AddUndoCapture(new UINode[1] { uINode }, null);
		}
		if (connectSocket != null && uINodeSocket != null)
		{
			if (connectMove)
			{
				MoveConnections(connectSocket, uINodeSocket, canUndo);
			}
			else
			{
				CreateConnection(connectSocket, uINodeSocket, canUndo);
			}
		}
		else if (canUndo)
		{
			AfterGraphChanged();
		}
		return uINode;
	}

	public void AddNode(UINode node, bool select)
	{
		if (node != null)
		{
			SetNodePosition(node, node.DesignPosition.XY());
			node.SetGraph(this);
			Nodes.Add(node);
			AddContent(node);
			if (select)
			{
				SelectNode(node);
				node.Focus();
			}
		}
	}

	public void AddNodes(UINode[] nodes)
	{
		if (nodes != null)
		{
			foreach (UINode node in nodes)
			{
				AddNode(node, select: false);
			}
		}
	}

	public void RemoveNodes(UINode[] nodes, bool canUndo = false)
	{
		if (nodes == null)
		{
			return;
		}
		HashSet<UINodeConnection> hashSet = new HashSet<UINodeConnection>();
		foreach (UINode uINode in nodes)
		{
			if (uINode != null)
			{
				uINode.GetAllConnections(hashSet);
				Nodes.Remove(uINode);
				RemoveContent(uINode);
			}
		}
		foreach (UINodeConnection item in hashSet)
		{
			RemoveConnection(item);
		}
		if (canUndo)
		{
			RemoveUndoCapture(nodes, (hashSet.Count > 0) ? hashSet.ToArray() : null);
			AfterGraphChanged();
		}
	}

	public void AddConnection(UINodeConnection conn)
	{
		if (conn != null)
		{
			conn.Source?.AddOutputConnection(conn);
			conn.Destination?.SetInputConnection(conn, null);
			conn.UpdateConnectionLine();
			conn.UpdateColours();
			Connections.Add(conn);
			AddContent(conn);
			conn.SendToBack();
		}
	}

	public void AddConnections(UINodeConnection[] conns)
	{
		if (conns != null)
		{
			foreach (UINodeConnection conn in conns)
			{
				AddConnection(conn);
			}
		}
	}

	public void RemoveConnection(UINodeConnection conn)
	{
		if (conn != null)
		{
			conn.Source?.RemoveOutputConnection(conn);
			conn.Destination?.SetInputConnection(null, null);
			Connections.Remove(conn);
			RemoveContent(conn);
		}
	}

	public void RemoveConnections(UINodeConnection[] conns)
	{
		if (conns != null)
		{
			foreach (UINodeConnection conn in conns)
			{
				RemoveConnection(conn);
			}
		}
	}

	public UINodeConnection CreateConnection(UINodeSocket source, UINodeSocket dest, bool canUndo)
	{
		if (source == null)
		{
			return null;
		}
		if (dest == null)
		{
			return null;
		}
		if (source.IsInput && dest.IsOutput)
		{
			UINodeSocket uINodeSocket = source;
			source = dest;
			dest = uINodeSocket;
		}
		if (dest.IsConnectedTo(source))
		{
			return null;
		}
		if (source.IsConnectedTo(dest))
		{
			return null;
		}
		UINodeConnection uINodeConnection = new UINodeConnection(source, dest);
		UINodeConnection inputConnection = dest.InputConnection;
		RemoveConnection(inputConnection);
		AddConnection(uINodeConnection);
		if (canUndo)
		{
			ConnectUndoCapture(new UINodeConnection[1] { uINodeConnection }, (inputConnection == null) ? null : new UINodeConnection[1] { inputConnection });
			AfterGraphChanged();
		}
		return uINodeConnection;
	}

	public void RemoveConnections(UINodeSocket socket, bool canUndo)
	{
		if (socket == null)
		{
			return;
		}
		List<UINodeConnection> list = new List<UINodeConnection>();
		UINodeConnection inputConnection = socket.InputConnection;
		if (inputConnection != null)
		{
			list.Add(inputConnection);
		}
		UINodeConnection[] outputConnections = socket.OutputConnections;
		if (outputConnections != null)
		{
			UINodeConnection[] array = outputConnections;
			foreach (UINodeConnection item in array)
			{
				list.Add(item);
			}
		}
		foreach (UINodeConnection item2 in list)
		{
			RemoveConnection(item2);
		}
		if (canUndo && list.Count > 0)
		{
			ConnectUndoCapture(null, list.ToArray());
			AfterGraphChanged();
		}
	}

	public void MoveConnections(UINodeSocket fromSocket, UINodeSocket toSocket, bool canUndo)
	{
		if (toSocket == null || fromSocket == null || fromSocket == toSocket || fromSocket.IsInput != toSocket.IsInput)
		{
			return;
		}
		HashSet<UINodeConnection> hashSet = new HashSet<UINodeConnection>();
		HashSet<UINodeConnection> hashSet2 = new HashSet<UINodeConnection>();
		UINodeConnection inputConnection = fromSocket.InputConnection;
		if (inputConnection != null)
		{
			UINodeConnection inputConnection2 = toSocket.InputConnection;
			if (inputConnection2 != null)
			{
				hashSet2.Add(inputConnection2);
				RemoveConnection(inputConnection2);
			}
			hashSet2.Add(inputConnection);
			RemoveConnection(inputConnection);
			UINodeConnection uINodeConnection = CreateConnection(inputConnection.Source, toSocket, canUndo: false);
			if (uINodeConnection != null)
			{
				hashSet.Add(uINodeConnection);
			}
		}
		List<UINodeConnection> list = fromSocket.OutputConnections?.ToList();
		if (list != null)
		{
			foreach (UINodeConnection item in list)
			{
				if (item != null)
				{
					hashSet2.Add(item);
					RemoveConnection(item);
					UINodeConnection uINodeConnection2 = CreateConnection(toSocket, item.Destination, canUndo: false);
					if (uINodeConnection2 != null)
					{
						hashSet.Add(uINodeConnection2);
					}
				}
			}
		}
		if (canUndo)
		{
			UINodeConnection[] array = ((hashSet.Count > 0) ? hashSet.ToArray() : null);
			UINodeConnection[] array2 = ((hashSet2.Count > 0) ? hashSet2.ToArray() : null);
			if (array != null || array2 != null)
			{
				ConnectUndoCapture(array, array2);
				AfterGraphChanged();
			}
		}
	}

	public void AfterGraphNameChanged()
	{
		if (OnGraphNameChanged != null)
		{
			OnGraphNameChanged(this);
		}
	}

	public void AfterGraphChanged()
	{
		BuildApp();
		if (OnGraphChanged != null)
		{
			OnGraphChanged(this);
		}
	}

	public void SocketConstChanged(UINodeSocket socket)
	{
		AfterGraphChanged();
	}

	public void ClearSelection()
	{
		foreach (UINode selectedNode in SelectedNodes)
		{
			selectedNode.IsSelected = false;
		}
		SelectedNodes.Clear();
	}

	public void SelectNode(UINode node, bool addRem = false)
	{
		if (addRem)
		{
			if (node != null)
			{
				SetNodeSelected(node, !node.IsSelected);
			}
			return;
		}
		ClearSelection();
		if (node != null)
		{
			SetNodeSelected(node, selected: true);
		}
	}

	public void SelectNodes(UINode[] nodes, bool add = false)
	{
		if (!add)
		{
			ClearSelection();
		}
		if (nodes != null)
		{
			foreach (UINode node in nodes)
			{
				SetNodeSelected(node, selected: true);
			}
		}
	}

	private void SetNodeSelected(UINode node, bool selected)
	{
		if (node != null)
		{
			if (selected)
			{
				SelectedNodes.Add(node);
			}
			else
			{
				SelectedNodes.Remove(node);
			}
			node.IsSelected = selected;
		}
	}

	private void RestoreSelectionFromUndoStack()
	{
		foreach (UINodeGraphUndoStep item in UndoStack)
		{
			if (item != null)
			{
				if (item.Type == "Select")
				{
					SelectNodes(item.SelectedNodes);
					return;
				}
				if (item.Type == "Add")
				{
					SelectNodes(item.AddedNodes);
					return;
				}
			}
		}
		ClearSelection();
	}

	public void DeleteSelection()
	{
		List<UINode> list = new List<UINode>();
		foreach (UINode selectedNode in SelectedNodes)
		{
			if (selectedNode != null && !selectedNode.IsOutputNode)
			{
				list.Add(selectedNode);
			}
		}
		RemoveNodes(list.ToArray(), canUndo: true);
		ClearSelection();
	}

	public void SelectAll()
	{
		SelectionUndoCapture(finish: false);
		foreach (UINode node in Nodes)
		{
			SetNodeSelected(node, selected: true);
		}
		SelectionUndoCapture(finish: true);
	}

	public void Cut()
	{
		Copy();
		DeleteSelection();
	}

	public void Copy()
	{
		Clipboard.SetText(GetGraphCode(SelectedNodes));
	}

	public void Paste()
	{
		string text = Clipboard.GetText();
		ParseGraphCode(text, paste: true);
	}

	public void DuplicateSelection()
	{
		string graphCode = GetGraphCode(SelectedNodes);
		ParseGraphCode(graphCode, paste: false, duplicate: true);
	}

	public void Undo()
	{
		UndoStack.TryPop(out var result);
		if (result != null)
		{
			RedoStack.Push(result);
			UndoStack.TryPeek(out var result2);
			switch (result.Type)
			{
			case "Select":
				SelectionUndo(result2);
				break;
			case "Move":
				MovementUndo(result2);
				break;
			case "Add":
				AddUndo(result, redo: false);
				break;
			case "Remove":
				RemoveUndo(result, redo: false);
				break;
			case "Connect":
				ConnectUndo(result, redo: false);
				break;
			}
		}
	}

	public void Redo()
	{
		RedoStack.TryPop(out var result);
		if (result != null)
		{
			UndoStack.Push(result);
			switch (result.Type)
			{
			case "Select":
				SelectionUndo(result);
				break;
			case "Move":
				MovementUndo(result);
				break;
			case "Add":
				AddUndo(result, redo: true);
				break;
			case "Remove":
				RemoveUndo(result, redo: true);
				break;
			case "Connect":
				ConnectUndo(result, redo: true);
				break;
			}
		}
	}

	public void Save(bool saveAs)
	{
		EnsureApp();
		BuildApp();
		App.GraphCode = GetGraphCode();
		if (SaveAction != null)
		{
			SaveAction(saveAs);
		}
	}

	private UINodeGraphUndoStep GetUndoStep(string type, bool createNew)
	{
		UINodeGraphUndoStep result = (createNew ? new UINodeGraphUndoStep
		{
			Type = type
		} : null);
		if (createNew)
		{
			UndoStack.Push(result);
		}
		else
		{
			UndoStack.TryPeek(out result);
		}
		RedoStack.Clear();
		return result;
	}

	private void SelectionUndoCapture(bool finish)
	{
		UINodeGraphUndoStep undoStep = GetUndoStep("Select", finish);
		if (undoStep != null)
		{
			undoStep.SelectedNodes = SelectedNodes.ToArray();
		}
	}

	private void MovementUndoCapture(bool finish)
	{
		UINodeGraphUndoStep undoStep = GetUndoStep("Move", finish);
		if (undoStep == null)
		{
			return;
		}
		(UINode, Vector2)[] array = new (UINode, Vector2)[SelectedNodes.Count];
		int num = 0;
		foreach (UINode selectedNode in SelectedNodes)
		{
			array[num++] = (selectedNode, selectedNode.DesignPosition.XY());
		}
		undoStep.MovedNodes = array;
	}

	private void AddUndoCapture(UINode[] nodes, UINodeConnection[] conns)
	{
		UINodeGraphUndoStep undoStep = GetUndoStep("Add", createNew: true);
		undoStep.AddedNodes = nodes;
		undoStep.AddedConnections = conns;
	}

	private void RemoveUndoCapture(UINode[] nodes, UINodeConnection[] conns)
	{
		UINodeGraphUndoStep undoStep = GetUndoStep("Remove", createNew: true);
		undoStep.RemovedNodes = nodes;
		undoStep.RemovedConnections = conns;
	}

	private void ConnectUndoCapture(UINodeConnection[] addConns, UINodeConnection[] remConns)
	{
		UINodeGraphUndoStep undoStep = GetUndoStep("Connect", createNew: true);
		undoStep.AddedConnections = addConns;
		undoStep.RemovedConnections = remConns;
	}

	private void SelectionUndo(UINodeGraphUndoStep step)
	{
		SelectNodes(step?.SelectedNodes);
	}

	private void MovementUndo(UINodeGraphUndoStep step)
	{
		if (step == null || step.MovedNodes == null)
		{
			return;
		}
		(UINode, Vector2)[] movedNodes = step.MovedNodes;
		for (int i = 0; i < movedNodes.Length; i++)
		{
			(UINode, Vector2) tuple = movedNodes[i];
			var (uINode, _) = tuple;
			if (uINode != null)
			{
				Vector2 pos = tuple.Item2;
				SetNodePosition(uINode, in pos);
			}
		}
		movedNodes = step.MovedNodes;
		for (int i = 0; i < movedNodes.Length; i++)
		{
			movedNodes[i].Item1?.UpdateConnectionLines();
		}
	}

	private void AddUndo(UINodeGraphUndoStep step, bool redo)
	{
		if (step != null)
		{
			if (redo)
			{
				AddNodes(step.AddedNodes);
				AddConnections(step.AddedConnections);
				SelectNodes(step.AddedNodes);
			}
			else
			{
				RemoveNodes(step.AddedNodes);
				RemoveConnections(step.AddedConnections);
				RestoreSelectionFromUndoStack();
			}
			AfterGraphChanged();
		}
	}

	private void RemoveUndo(UINodeGraphUndoStep step, bool redo)
	{
		if (step != null)
		{
			if (redo)
			{
				RemoveNodes(step.RemovedNodes);
				RemoveConnections(step.RemovedConnections);
				ClearSelection();
			}
			else
			{
				AddNodes(step.RemovedNodes);
				AddConnections(step.RemovedConnections);
				SelectNodes(step.RemovedNodes);
			}
			AfterGraphChanged();
		}
	}

	private void ConnectUndo(UINodeGraphUndoStep step, bool redo)
	{
		if (step != null)
		{
			if (redo)
			{
				RemoveConnections(step.RemovedConnections);
				AddConnections(step.AddedConnections);
			}
			else
			{
				RemoveConnections(step.AddedConnections);
				AddConnections(step.RemovedConnections);
			}
			AfterGraphChanged();
		}
	}

	private void BeginSelectionMarquee()
	{
		Vector2 p = GetClientMousePosition();
		SelectionMarquee.UpdateMarquee(in p, in p);
		SelectionMarquee.Visible = true;
	}

	private void UpdateSelectionMarquee()
	{
		SelectionMarquee.UpdateMarquee(in SelectionMarquee.MarqueeP1, GetClientMousePosition());
	}

	private void FinishSelectionMarquee()
	{
		if (!SelectionMarquee.Visible)
		{
			return;
		}
		SelectionUndoCapture(finish: false);
		SelectionMarquee.Visible = false;
		bool flag = SelectedNodes.Count == 0;
		Vector2 contentPosition = GetContentPosition(in SelectionMarquee.MarqueeP1);
		Vector2 contentPosition2 = GetContentPosition(in SelectionMarquee.MarqueeP2);
		bool flag2 = (Canvas.KeyModifiers & InputKeys.Control) != 0;
		bool flag3 = (Canvas.KeyModifiers & InputKeys.Shift) != 0;
		if (!(flag2 | flag3))
		{
			ClearSelection();
		}
		if (contentPosition != contentPosition2)
		{
			Vector2 box1min = Vector2.Min(contentPosition, contentPosition2);
			Vector2 box1max = Vector2.Max(contentPosition, contentPosition2);
			foreach (UINode node in Nodes)
			{
				if (node != null)
				{
					Vector2 box2min = node.Position.XY();
					if (Collision.BoxContainsBox2D(in box1min, in box1max, in box2min, box2min + node.Size.XY()) != ContainmentType.Disjoint)
					{
						SetNodeSelected(node, !flag2 || !node.IsSelected);
					}
				}
			}
		}
		if (!flag || SelectedNodes.Count != 0)
		{
			SelectionUndoCapture(finish: true);
		}
	}

	private void CancelSelectionMarquee()
	{
		SelectionMarquee.Visible = false;
	}

	private void BeginDragNode(UINode node)
	{
		bool flag = (Canvas.KeyModifiers & InputKeys.Control) != 0;
		bool flag2 = (Canvas.KeyModifiers & InputKeys.Shift) != 0;
		bool flag3 = flag | flag2;
		if (!node.IsSelected | flag3)
		{
			SelectionUndoCapture(finish: false);
			SelectNode(node, flag3);
			SelectionUndoCapture(finish: true);
		}
		DragNode = (flag3 ? null : node);
		DragNodeStartPos = node.DesignPosition.XY();
		DragMousePos = Canvas.MousePosition;
		DragMouseMoved = false;
		if (DragNode != null)
		{
			MovementUndoCapture(finish: false);
		}
	}

	private void UpdateDragNode()
	{
		Vector2 mousePosition = Canvas.MousePosition;
		Vector2 vector = (mousePosition - DragMousePos) / Zoom;
		DragMousePos = mousePosition;
		if (!(vector != Vector2.Zero))
		{
			return;
		}
		DragMouseMoved = true;
		foreach (UINode selectedNode in SelectedNodes)
		{
			SetNodePosition(selectedNode, selectedNode.DesignPosition.XY() + vector);
		}
		foreach (UINode selectedNode2 in SelectedNodes)
		{
			selectedNode2.UpdateConnectionLines();
		}
	}

	private void FinishDragNode(UINode node)
	{
		DragNode = null;
		if (!DragMouseMoved)
		{
			return;
		}
		DragMouseMoved = false;
		Vector2 vector = node.DesignPosition.XY();
		Vector2 pos = vector.QuantizeRound(GridSize);
		Vector2 vector2 = pos - vector;
		SetNodePosition(node, in pos);
		foreach (UINode selectedNode in SelectedNodes)
		{
			if (selectedNode != node)
			{
				SetNodePosition(selectedNode, selectedNode.DesignPosition.XY() + vector2);
			}
		}
		foreach (UINode selectedNode2 in SelectedNodes)
		{
			selectedNode2.UpdateConnectionLines();
		}
		if (pos != DragNodeStartPos)
		{
			MovementUndoCapture(finish: true);
		}
		ResizeForChildren(forceContentResize: true);
	}

	private void CancelDragNode()
	{
		DragNode = null;
	}

	private void BeginDragSocket(UINodeSocket socket)
	{
		if (DragSocket != null)
		{
			CancelDragSocket();
		}
		DragSocket = socket;
		DragSocketTarget = null;
		if (!socket.IsConnected)
		{
			bool isInput = socket.IsInput;
			DragConnectionPreview.Source = (isInput ? null : socket);
			DragConnectionPreview.Destination = (isInput ? socket : null);
			DragConnectionPreview.UpdateColours();
		}
		socket.UpdateTexture(!socket.IsConnected);
	}

	private void UpdateDragSocket()
	{
		bool flag = (Canvas.KeyModifiers & InputKeys.Control) != 0;
		Vector2 contentPosition = GetContentPosition(GetClientMousePosition());
		bool isConnected = DragSocket.IsConnected;
		if (isConnected)
		{
			if (DragSocket.InputConnection != null)
			{
				UINodeConnection inputConnection = DragSocket.InputConnection;
				inputConnection.Destination = null;
				inputConnection.UpdateConnectionLine(contentPosition);
				inputConnection.Destination = DragSocket;
			}
			if (DragSocket.OutputConnections != null)
			{
				UINodeConnection[] outputConnections = DragSocket.OutputConnections;
				foreach (UINodeConnection obj in outputConnections)
				{
					obj.Source = null;
					obj.UpdateConnectionLine(contentPosition);
					obj.Source = DragSocket;
				}
			}
		}
		else
		{
			DragConnectionPreview.UpdateConnectionLine(contentPosition);
			DragConnectionPreview.Visible = true;
		}
		DragSocketTarget = null;
		foreach (UIControl hoveredControl in Canvas.HoveredControls)
		{
			if (hoveredControl is UINodeSocket dragSocketTarget)
			{
				DragSocketTarget = dragSocketTarget;
				break;
			}
			if (hoveredControl is UINode { OutputSockets: { } outputSockets } uINode && outputSockets.Length != 0)
			{
				DragSocketTarget = uINode.OutputSockets[0];
			}
		}
		if (DragSocketTarget != null)
		{
			if (DragSocketTarget == DragSocket)
			{
				DragConnectHint.HideToolTip();
				return;
			}
			bool connectionOk = IsConnectionValid(DragSocket, DragSocketTarget, isConnected, out var message);
			DragConnectHint.ShowConnectHint(Canvas, connectionOk, message);
		}
		else if (flag & isConnected)
		{
			DragConnectHint.ShowDisconnectHint(Canvas, DragSocket);
		}
		else
		{
			DragConnectHint.ShowNewNodeHint(Canvas);
		}
	}

	private void FinishDragSocket(UINodeSocket socket)
	{
		if (DragSocket == null || DragSocket != socket)
		{
			return;
		}
		DragConnectHint.HideToolTip();
		bool isConnected = DragSocket.IsConnected;
		bool flag = (Canvas.KeyModifiers & InputKeys.Control) != 0;
		if (DragSocketTarget != null)
		{
			DragConnectionPreview.Visible = false;
			if (DragSocketTarget != DragSocket && IsConnectionValid(DragSocket, DragSocketTarget, isConnected, out var _))
			{
				if (isConnected)
				{
					MoveConnections(DragSocket, DragSocketTarget, canUndo: true);
				}
				else
				{
					CreateConnection(DragSocket, DragSocketTarget, canUndo: true);
				}
			}
		}
		else
		{
			if (!(flag & isConnected))
			{
				AddPopup.ShowAddPopup(DragSocket, isConnected);
				DragSocket = null;
				return;
			}
			RemoveConnections(DragSocket, canUndo: true);
			DragConnectionPreview.Visible = false;
		}
		DragSocket.UpdateConnectionLines();
		DragSocket.UpdateTexture();
		DragSocket = null;
	}

	private void CancelDragSocket()
	{
		if (DragSocket != null)
		{
			DragSocket.UpdateConnectionLines();
			DragSocket.UpdateTexture();
			DragSocket = null;
			DragConnectionPreview.Visible = false;
			DragConnectionPreview.Source = null;
			DragConnectionPreview.Destination = null;
			DragConnectionPreview.UpdateConnectionLine();
			DragConnectHint.HideToolTip();
		}
	}

	public void CancelDragging()
	{
		CancelDragNode();
		CancelDragSocket();
		CancelSelectionMarquee();
	}

	public void NodeMouseDown(UINode node, int button, int clicks)
	{
		node.BringToFront();
		if (button == 0)
		{
			BeginDragNode(node);
		}
	}

	public void NodeMouseUp(UINode node, int button, int clicks)
	{
		if (button == 0)
		{
			FinishDragNode(node);
		}
		if (button == 1)
		{
			CancelSelectionMarquee();
			if (DragSocket != null)
			{
				CancelDragSocket();
			}
			else if (!DragMouseMoved)
			{
				CancelDragNode();
				NodePopup.ShowPopupUnderMouse();
			}
		}
	}

	public void SocketMouseDown(UINodeSocket socket, int button, int clicks)
	{
		if (button == 0)
		{
			BeginDragSocket(socket);
		}
	}

	public void SocketMouseUp(UINodeSocket socket, int button, int clicks)
	{
		if (button == 0)
		{
			FinishDragSocket(socket);
		}
		if (button == 1)
		{
			CancelDragSocket();
			CancelSelectionMarquee();
			SocketPopup.Socket = socket;
			SocketPopup.ShowPopupUnderMouse();
		}
	}

	public override void MouseDown(int button, int clicks)
	{
		base.MouseDown(button, clicks);
		if (button == 0)
		{
			BeginSelectionMarquee();
		}
	}

	public override void MouseUp(int button, int clicks)
	{
		base.MouseUp(button, clicks);
		if (button == 0)
		{
			FinishSelectionMarquee();
		}
		if (button != 1)
		{
			return;
		}
		CancelSelectionMarquee();
		if (GetContentDragDelta() == Vector2.Zero)
		{
			if (DragSocket != null)
			{
				CancelDragSocket();
			}
			else
			{
				AddPopup.ShowAddPopup();
			}
		}
	}

	public override void Update()
	{
		base.Update();
		if (SelectionMarquee.Visible)
		{
			UpdateSelectionMarquee();
		}
	}

	public override void RenderThreadSync()
	{
		if (ZoomTarget != Zoom)
		{
			UpdateZoom();
		}
		if (DragNode != null)
		{
			UpdateDragNode();
		}
		if (DragSocket != null)
		{
			UpdateDragSocket();
		}
		base.RenderThreadSync();
	}

	public override void KeyStroke(in InputKeyStroke key)
	{
		base.KeyStroke(in key);
		if (!key.Pressed)
		{
			return;
		}
		bool saveAs = (key.Modifier & InputKeys.Shift) != 0;
		bool flag = (key.Modifier & InputKeys.Control) != 0;
		InputKeys key2 = key.Key;
		if (key2 == InputKeys.Back || key2 == InputKeys.Delete)
		{
			DeleteSelection();
		}
		if (flag)
		{
			switch (key.Key)
			{
			case InputKeys.A:
				SelectAll();
				break;
			case InputKeys.X:
				Cut();
				break;
			case InputKeys.C:
				Copy();
				break;
			case InputKeys.V:
				Paste();
				break;
			case InputKeys.Z:
				Undo();
				break;
			case InputKeys.Y:
				Redo();
				break;
			case InputKeys.D:
				DuplicateSelection();
				break;
			case InputKeys.S:
				Save(saveAs);
				break;
			}
		}
	}

	public override void Scroll(float value)
	{
		base.Scroll(value);
		int num = 3;
		for (int i = 0; i < ZoomLevels.Length; i++)
		{
			if (ZoomLevels[i] >= Zoom)
			{
				num = i;
				break;
			}
		}
		if (value < 0f)
		{
			SetZoom(ZoomLevels[Math.Max(num - 1, 0)]);
		}
		if (value > 0f)
		{
			SetZoom(ZoomLevels[Math.Min(num + 1, ZoomLevels.Length - 1)]);
		}
	}

	public bool IsConnectionValid(UINodeSocket a, UINodeSocket b, bool move, out string message)
	{
		if (a == null || b == null || a == b)
		{
			message = "No connection";
			return false;
		}
		UINode node = a.Node;
		UINode node2 = b.Node;
		if (node == null || node2 == null)
		{
			message = "No connection";
			return false;
		}
		bool isInput = a.IsInput;
		bool isInput2 = b.IsInput;
		UINodeSocket uINodeSocket;
		if (move)
		{
			uINodeSocket = a;
		}
		else
		{
			uINodeSocket = (isInput ? b : a);
		}
		UINodeSocket uINodeSocket2;
		if (move)
		{
			uINodeSocket2 = b;
		}
		else
		{
			uINodeSocket2 = (isInput ? a : b);
		}
		string text = null;
		if (move)
		{
			if (isInput != isInput2)
			{
				string text2 = (isInput2 ? "Input" : "Output");
				message = text2 + " cannot connect to " + text2;
				return false;
			}
			if (isInput)
			{
				uINodeSocket = a.InputConnection?.Source;
				uINodeSocket2 = b;
				if (uINodeSocket == null)
				{
					message = "No input connection to move";
					return false;
				}
				if (uINodeSocket.Node == uINodeSocket2.Node)
				{
					message = "Cannot connect a node to itself";
					return false;
				}
				if (IsNodeDependent(uINodeSocket.Node, uINodeSocket2.Node))
				{
					message = "Connection would create a circular dependency";
					return false;
				}
			}
			else
			{
				uINodeSocket = b;
				uINodeSocket2 = null;
				UINodeConnection[] outputConnections = a.OutputConnections;
				if (outputConnections != null)
				{
					text = ((outputConnections.Length > 1) ? $"{outputConnections.Length} sockets" : null);
					UINodeConnection[] array = outputConnections;
					foreach (UINodeConnection uINodeConnection in array)
					{
						if (uINodeConnection?.Destination != null)
						{
							uINodeSocket2 = uINodeConnection.Destination;
							break;
						}
					}
				}
				if (uINodeSocket2 == null)
				{
					message = "No output connection to move";
					return false;
				}
				if (outputConnections != null)
				{
					UINodeConnection[] array = outputConnections;
					for (int i = 0; i < array.Length; i++)
					{
						UINode uINode = array[i]?.Destination?.Node;
						if (uINode != null)
						{
							if (uINode == uINodeSocket.Node)
							{
								message = "Cannot connect a node to itself";
								return false;
							}
							if (IsNodeDependent(uINodeSocket.Node, uINode))
							{
								message = "Connection would create a circular dependency";
								return false;
							}
						}
					}
				}
			}
		}
		else
		{
			if (isInput == isInput2)
			{
				string text3 = (isInput ? "Input" : "Output");
				message = text3 + " cannot connect to " + text3;
				return false;
			}
			if (a.Node == b.Node)
			{
				message = "Cannot connect a node to itself";
				return false;
			}
			if (IsNodeDependent(uINodeSocket.Node, uINodeSocket2.Node))
			{
				message = "Connection would create a circular dependency";
				return false;
			}
			if (uINodeSocket2.IsConnectedTo(uINodeSocket) || uINodeSocket.IsConnectedTo(uINodeSocket2))
			{
				message = "Sockets are already connected";
				return false;
			}
		}
		if (a.Type != b.Type)
		{
			bool flag = false;
			if (a.CanSetParamType(b.Type))
			{
				flag = true;
			}
			if (b.CanSetParamType(a.Type))
			{
				flag = true;
			}
			if (!flag)
			{
				string text4 = a.Type.ToString();
				string text5 = b.Type.ToString();
				if (a.Type == BaseFieldType.None)
				{
					text4 = node.Title ?? text4;
				}
				if (b.Type == BaseFieldType.None)
				{
					text5 = node2.Title ?? text5;
				}
				message = text4 + " is not compatible with " + text5;
				return false;
			}
		}
		string text6 = ((!string.IsNullOrEmpty(uINodeSocket.Name)) ? uINodeSocket.Name : (uINodeSocket.Node?.Title ?? uINodeSocket.Type.ToString()));
		string text7 = ((!string.IsNullOrEmpty(uINodeSocket2.Name)) ? uINodeSocket2.Name : (uINodeSocket2.Node?.Title ?? uINodeSocket2.Type.ToString()));
		message = "Connect " + text6 + " to " + (text ?? text7);
		return true;
	}

	public bool IsNodeDependent(UINode node, UINode dependentOn)
	{
		if (node == dependentOn)
		{
			return true;
		}
		if (node == null)
		{
			return false;
		}
		if (node.InputSockets != null)
		{
			UINodeSocket[] inputSockets = node.InputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				UINode uINode = inputSockets[i]?.InputConnection?.Source?.Node;
				if (uINode != null && IsNodeDependent(uINode, dependentOn))
				{
					return true;
				}
			}
		}
		return false;
	}
}
