using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UINode : UIControl
{
	public UINodeGraph Graph;

	public UIText TitleBar;

	public float TitleHeight = 24f;

	public float DesignWidth;

	public float Zoom = 1f;

	public UINodeSocket[] InputSockets;

	public UINodeSocket[] OutputSockets;

	public UIBorder SelectionOutline;

	public NodeAppOpDef OpDef;

	public bool IsOutputNode;

	public bool HasInputConnection
	{
		get
		{
			if (InputSockets != null)
			{
				UINodeSocket[] inputSockets = InputSockets;
				for (int i = 0; i < inputSockets.Length; i++)
				{
					if (inputSockets[i]?.InputConnection != null)
					{
						return true;
					}
				}
			}
			return false;
		}
	}

	public bool HasOutputConnection
	{
		get
		{
			if (OutputSockets != null)
			{
				UINodeSocket[] outputSockets = OutputSockets;
				foreach (UINodeSocket uINodeSocket in outputSockets)
				{
					if (uINodeSocket?.OutputConnections == null)
					{
						continue;
					}
					UINodeConnection[] outputConnections = uINodeSocket.OutputConnections;
					for (int j = 0; j < outputConnections.Length; j++)
					{
						if (outputConnections[j] != null)
						{
							return true;
						}
					}
				}
			}
			return false;
		}
	}

	public bool IsSelected
	{
		get
		{
			return SelectionOutline.Visible;
		}
		set
		{
			SelectionOutline.Visible = value;
		}
	}

	public bool IsNumeric => OpDef.NumericType != NodeAppOpNumericType.None;

	public string Title
	{
		get
		{
			return TitleBar?.Text;
		}
		set
		{
			TitleBar?.SetText(value);
		}
	}

	public UINode(string title, float designWidth = 100f)
	{
		SetDesignSize(designWidth, TitleHeight);
		DesignWidth = designWidth;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.4f);
		CaptureKeyStrokes = true;
		CanFocus = true;
		SelectionOutline = new UIBorder(new Vector2(designWidth, TitleHeight) + new Vector2(4f));
		SelectionOutline.SetDesignPosition(-2f, -2f);
		SelectionOutline.Anchor = UIAnchor.All;
		SelectionOutline.DrawBacking = true;
		SelectionOutline.BackColour = new ColourF(0f, 0f, 0f, 0.3f);
		SelectionOutline.Visible = false;
		Add(SelectionOutline);
		if (!string.IsNullOrEmpty(title))
		{
			TitleBar = new UIText(title);
			TitleBar.SetDesignSize(designWidth, TitleHeight);
			TitleBar.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
			TitleBar.TextOffset = new Vector2(10f, 2f);
			TitleBar.TextAlign = UITextAlign.Left;
			TitleBar.TextAutoEllipsis = true;
			TitleBar.DrawBacking = true;
			TitleBar.BackColour = new ColourF(0f, 0f, 0f, 0.5f);
			Add(TitleBar);
		}
	}

	public UINode(in NodeAppOpDef opdef, bool useDefaults = true)
		: this(opdef.Name)
	{
		OpDef = opdef;
		UINodeSocket[] outputs = new UINodeSocket[1]
		{
			new UINodeSocket(UINodeSocketDirection.Output, in opdef.Output)
		};
		int num = opdef.Inputs?.Length ?? 0;
		UINodeSocket[] array = ((num > 0) ? new UINodeSocket[num] : null);
		for (int i = 0; i < num; i++)
		{
			ref NodeAppParamDef reference = ref opdef.Inputs[i];
			UINodeSocket uINodeSocket = (array[i] = new UINodeSocket(UINodeSocketDirection.Input, in reference));
			if (useDefaults)
			{
				uINodeSocket.SetInputConnection(null, reference.DefaultString);
			}
		}
		InitSockets(array, outputs);
	}

	public UINode(in NodeAppOutputDef output)
		: this(output.Name)
	{
		IsOutputNode = true;
		if (TitleBar != null)
		{
			TitleBar.BackColour = new ColourF(0.2f, 0f, 0f, 0.5f);
		}
		NodeAppParamDef def = new NodeAppParamDef
		{
			Type = output.Type
		};
		UINodeSocket[] inputs = new UINodeSocket[1]
		{
			new UINodeSocket(UINodeSocketDirection.Input, in def)
		};
		InitSockets(inputs, null);
	}

	public void SetGraph(UINodeGraph graph)
	{
		Graph = graph;
		UpdateColours();
		if (graph?.Zoom != Zoom)
		{
			SetZoom(graph.Zoom);
		}
	}

	public void InitSockets(UINodeSocket[] inputs, UINodeSocket[] outputs)
	{
		InputSockets = inputs;
		OutputSockets = outputs;
		ArrangeUI();
		Add(InputSockets);
		Add(OutputSockets);
	}

	public void SetZoom(float zoom)
	{
		Zoom = zoom;
		UIFont uIFont;
		if (zoom <= 0.5f)
		{
			uIFont = UIFont.TinyFont;
		}
		else
		{
			uIFont = ((zoom < 1.5f) ? UIFont.SmallFont : UIFont.MediumFont);
		}
		Vector2 textOffset = (new Vector2(10f, (zoom > 1.5f) ? 4 : ((zoom >= 1f) ? 2 : 0)) * zoom).Round();
		float y = Math.Max(uIFont.RequiredHeight, MathF.Round(TitleHeight * zoom));
		TitleBar.SetDesignSize(DesignWidth, y);
		TitleBar.TextOffset = textOffset;
		TitleBar.SetFont(uIFont);
		if (InputSockets != null)
		{
			UINodeSocket[] inputSockets = InputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				inputSockets[i].SetZoom(zoom);
			}
		}
		if (OutputSockets != null)
		{
			UINodeSocket[] inputSockets = OutputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				inputSockets[i].SetZoom(zoom);
			}
		}
		ArrangeUI();
	}

	public void ArrangeUI()
	{
		int num = InputSockets?.Length ?? 0;
		int num2 = OutputSockets?.Length ?? 0;
		int num3 = Math.Max(num, num2);
		int num4 = ((Zoom >= 1f) ? 2 : 0);
		float num5 = DesignWidth * Zoom;
		float num6 = TitleBar?.Size.Y ?? 0f;
		float num7 = num6;
		for (int i = 0; i < num3; i++)
		{
			UINodeSocket obj = ((i < num) ? InputSockets[i] : null);
			UINodeSocket uINodeSocket = ((i < num2) ? OutputSockets[i] : null);
			float val = (obj?.Size.X ?? 0f) + (uINodeSocket?.Size.X ?? 0f);
			float num8 = Math.Max(obj?.Size.Y ?? 0f, uINodeSocket?.Size.Y ?? 0f) + (float)num4;
			num5 = Math.Max(num5, val);
			num7 += num8;
		}
		SetSize(new Vector3(num5, num7, 0f));
		float num9 = num6;
		for (int j = 0; j < num3; j++)
		{
			UINodeSocket uINodeSocket2 = ((j < num) ? InputSockets[j] : null);
			UINodeSocket uINodeSocket3 = ((j < num2) ? OutputSockets[j] : null);
			float num10 = Math.Max(uINodeSocket2?.Size.Y ?? 0f, uINodeSocket3?.Size.Y ?? 0f) + (float)num4;
			uINodeSocket2?.SetDesignPosition(0f, num9);
			uINodeSocket3?.SetDesignPosition(num5 - uINodeSocket3.Size.X, num9);
			num9 += num10;
		}
		UpdateConnectionLines();
	}

	public BaseFieldType GetOutputType()
	{
		if (OutputSockets != null)
		{
			UINodeSocket[] outputSockets = OutputSockets;
			foreach (UINodeSocket uINodeSocket in outputSockets)
			{
				if (uINodeSocket != null)
				{
					return uINodeSocket.Type;
				}
			}
		}
		return BaseFieldType.None;
	}

	public bool CanSetParamType(BaseFieldType type)
	{
		return OpDef.CompatibleNumeric(type);
	}

	public void SetParamType(BaseFieldType type)
	{
		if (!IsNumeric)
		{
			return;
		}
		if (InputSockets != null)
		{
			for (int i = 0; i < InputSockets.Length; i++)
			{
				UINodeSocket uINodeSocket = InputSockets[i];
				if (uINodeSocket.ParamDef.Type == BaseFieldType.None)
				{
					uINodeSocket.Type = type;
				}
			}
		}
		if (OutputSockets != null)
		{
			for (int j = 0; j < OutputSockets.Length; j++)
			{
				UINodeSocket uINodeSocket2 = OutputSockets[j];
				if (uINodeSocket2.ParamDef.Type == BaseFieldType.None)
				{
					uINodeSocket2.Type = type;
				}
			}
		}
		if (Graph != null)
		{
			UpdateColours();
		}
	}

	public void TryUpdateNumericType()
	{
		if (!IsNumeric)
		{
			return;
		}
		BaseFieldType outputType = GetOutputType();
		BaseFieldType baseFieldType = BaseFieldType.None;
		UINodeSocket[] inputSockets;
		if (InputSockets != null)
		{
			inputSockets = InputSockets;
			foreach (UINodeSocket uINodeSocket in inputSockets)
			{
				if (uINodeSocket.ParamDef.Type == BaseFieldType.None)
				{
					UINodeSocket uINodeSocket2 = uINodeSocket?.InputConnection?.Source;
					if (uINodeSocket2 != null && uINodeSocket2.Type != BaseFieldType.None)
					{
						baseFieldType = uINodeSocket2.Type;
						break;
					}
				}
			}
		}
		if (OutputSockets != null && baseFieldType == BaseFieldType.None)
		{
			inputSockets = OutputSockets;
			foreach (UINodeSocket uINodeSocket3 in inputSockets)
			{
				if (uINodeSocket3.ParamDef.Type != BaseFieldType.None)
				{
					continue;
				}
				UINodeConnection[] array = uINodeSocket3?.OutputConnections;
				if (array == null)
				{
					continue;
				}
				UINodeConnection[] array2 = array;
				for (int j = 0; j < array2.Length; j++)
				{
					UINodeSocket uINodeSocket4 = array2[j]?.Destination;
					if (uINodeSocket4 != null && uINodeSocket4.Type != BaseFieldType.None)
					{
						baseFieldType = uINodeSocket4.Type;
						break;
					}
				}
				if (baseFieldType != BaseFieldType.None)
				{
					break;
				}
			}
		}
		if (baseFieldType == outputType)
		{
			return;
		}
		SetParamType(baseFieldType);
		if (InputSockets != null)
		{
			inputSockets = InputSockets;
			foreach (UINodeSocket uINodeSocket5 in inputSockets)
			{
				if (uINodeSocket5.ParamDef.Type == BaseFieldType.None)
				{
					(uINodeSocket5?.InputConnection?.Source?.Node)?.TryUpdateNumericType();
				}
			}
		}
		if (OutputSockets == null)
		{
			return;
		}
		inputSockets = OutputSockets;
		foreach (UINodeSocket uINodeSocket6 in inputSockets)
		{
			if (uINodeSocket6.ParamDef.Type != BaseFieldType.None)
			{
				continue;
			}
			UINodeConnection[] array3 = uINodeSocket6?.OutputConnections;
			if (array3 != null)
			{
				UINodeConnection[] array2 = array3;
				for (int j = 0; j < array2.Length; j++)
				{
					(array2[j]?.Destination?.Node)?.TryUpdateNumericType();
				}
			}
		}
	}

	public void UpdateConnectionLines()
	{
		if (InputSockets != null)
		{
			UINodeSocket[] inputSockets = InputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				inputSockets[i]?.UpdateConnectionLines();
			}
		}
		if (OutputSockets != null)
		{
			UINodeSocket[] inputSockets = OutputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				inputSockets[i]?.UpdateConnectionLines();
			}
		}
	}

	public void UpdateColours()
	{
		SelectionOutline.SetBorderColour(in Graph.SelectionHighlightColour);
		if (InputSockets != null)
		{
			UINodeSocket[] inputSockets = InputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				inputSockets[i]?.UpdateColours();
			}
		}
		if (OutputSockets != null)
		{
			UINodeSocket[] inputSockets = OutputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				inputSockets[i]?.UpdateColours();
			}
		}
	}

	public override void MouseDown(int button, int clicks)
	{
		base.MouseDown(button, clicks);
		Graph?.NodeMouseDown(this, button, clicks);
	}

	public override void MouseUp(int button, int clicks)
	{
		base.MouseUp(button, clicks);
		Graph?.NodeMouseUp(this, button, clicks);
	}

	public override void KeyStroke(in InputKeyStroke key)
	{
		base.KeyStroke(in key);
		Graph?.KeyStroke(in key);
	}

	public void GetAllConnections(HashSet<UINodeConnection> result)
	{
		if (result == null)
		{
			return;
		}
		UINodeSocket[] inputSockets;
		if (InputSockets != null)
		{
			inputSockets = InputSockets;
			for (int i = 0; i < inputSockets.Length; i++)
			{
				UINodeConnection uINodeConnection = inputSockets[i]?.InputConnection;
				if (uINodeConnection != null)
				{
					result.Add(uINodeConnection);
				}
			}
		}
		if (OutputSockets == null)
		{
			return;
		}
		inputSockets = OutputSockets;
		for (int i = 0; i < inputSockets.Length; i++)
		{
			UINodeConnection[] outputConnections = inputSockets[i].OutputConnections;
			if (outputConnections == null)
			{
				continue;
			}
			UINodeConnection[] array = outputConnections;
			foreach (UINodeConnection uINodeConnection2 in array)
			{
				if (uINodeConnection2 != null)
				{
					result.Add(uINodeConnection2);
				}
			}
		}
	}

	public UINodeSocket GetInputSocket(int index)
	{
		if (index < 0)
		{
			return null;
		}
		UINodeSocket[] inputSockets = InputSockets;
		if (inputSockets == null)
		{
			return null;
		}
		if (index >= inputSockets.Length)
		{
			return null;
		}
		return inputSockets[index];
	}

	public UINodeSocket GetOutputSocket(int index)
	{
		if (index < 0)
		{
			return null;
		}
		UINodeSocket[] outputSockets = OutputSockets;
		if (outputSockets == null)
		{
			return null;
		}
		if (index >= outputSockets.Length)
		{
			return null;
		}
		return outputSockets[index];
	}

	public int GetInputSocketIndex(UINodeSocket socket)
	{
		UINodeSocket[] inputSockets = InputSockets;
		if (inputSockets == null)
		{
			return -1;
		}
		for (int i = 0; i < inputSockets.Length; i++)
		{
			if (inputSockets[i] == socket)
			{
				return i;
			}
		}
		return -1;
	}

	public int GetOutputSocketIndex(UINodeSocket socket)
	{
		UINodeSocket[] outputSockets = OutputSockets;
		if (outputSockets == null)
		{
			return -1;
		}
		for (int i = 0; i < outputSockets.Length; i++)
		{
			if (outputSockets[i] == socket)
			{
				return i;
			}
		}
		return -1;
	}

	public override string ToString()
	{
		return Title ?? OpDef.Type.ToString();
	}
}
