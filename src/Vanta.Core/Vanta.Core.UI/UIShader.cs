using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using Vanta.Core.Shaders;
using Vanta.Core.Utilities;
using SharpDX.DXGI;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;

namespace Vanta.Core.UI;

public class UIShader : Shader
{
	private class MeshCacheEntry : ShaderResourceCacheItem
	{
		public RenderableMesh Mesh;

		public override void Dispose()
		{
			Mesh?.Unload();
			Mesh = null;
		}
	}

	private class TextCacheEntry : ShaderResourceCacheItem
	{
		public SharpDX.Direct3D11.Buffer Buffer;

		public int CharCount;

		public override void Dispose()
		{
			Buffer?.Dispose();
			Buffer = null;
		}
	}

	public struct ScissorRect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	public ShaderCodeVS MainVS = CoreShaders.GetCode<ShaderCodeVS>("UIMainVS");

	public ShaderCodePS MainPS = CoreShaders.GetCode<ShaderCodePS>("UIMainPS");

	public ShaderCodeVS TextVS = CoreShaders.GetCode<ShaderCodeVS>("UITextVS");

	public ShaderCodeGS TextGS = CoreShaders.GetCode<ShaderCodeGS>("UITextGS");

	public ShaderCodePS TextPS = CoreShaders.GetCode<ShaderCodePS>("UITextPS");

	public UIShaderVars UIVars = new UIShaderVars();

	public UIShaderTextVars UITextVars = new UIShaderTextVars();

	public ShaderTexture Texture = new ShaderTexture("Texture");

	public ShaderPass MainPass;

	public ShaderPass TextPass;

	public ShaderTechnique MainTechnique = new ShaderTechnique("MainTechnique");

	private DeviceContext Context;

	private Matrix4x4 WorldViewProj;

	private RenderableMesh QuadMesh;

	private ShaderResourceCache<Mesh, MeshCacheEntry> MeshCache = new ShaderResourceCache<Mesh, MeshCacheEntry>();

	private ShaderResourceCache<UIText, TextCacheEntry> TextCache = new ShaderResourceCache<UIText, TextCacheEntry>();

	private UIChar[] TextCharBuffer = new UIChar[131072];

	public VertexLayout TextVertexLayout = new VertexLayout(8738uL, 21845uL);

	public int TextVertexStride = BufferUtil.GetStructSize<UIChar>();

	public Stack<ScissorRect> ScissorStack = new Stack<ScissorRect>();

	public float ScissorScaling = 1f;

	public UIShader()
	{
		Name = "UIShader";
		VarBuffers[UIVars.Name] = UIVars;
		VarBuffers[UITextVars.Name] = UITextVars;
		AllCode = new ShaderCode[5] { MainVS, MainPS, TextVS, TextGS, TextPS };
		MainVS.RequiredVertexLayout = new VertexLayout("PCT");
		TextVS.RequiredVertexLayout = TextVertexLayout;
		MainVS.InitVars(UIVars);
		MainPS.InitVars(UIVars);
		TextGS.InitVars(UIVars, UITextVars);
		TextPS.InitVars(UIVars, UITextVars);
		MainPS.InitTextures(Texture);
		TextPS.InitTextures(Texture);
		MainPass = new ShaderPass(MainVS, MainPS);
		TextPass = new ShaderPass(TextVS, TextGS, TextPS);
		MainTechnique.Init(MainPass, TextPass);
		Techniques[MainTechnique.Name] = MainTechnique;
	}

	public override Shader Create()
	{
		return new UIShader();
	}

	public override void Unload()
	{
		base.Unload();
		MeshCache.Dispose();
		TextCache.Dispose();
	}

	public override bool Render(DeviceContext context, RenderableSceneView view, ref RenderableMeshInst inst)
	{
		UICanvas uICanvas = (inst.Inst.EntityRef as UIEntity)?.Canvas;
		UIControl uIControl = uICanvas?.Control;
		if (uIControl == null)
		{
			return true;
		}
		Context = context;
		WorldViewProj = inst.Inst.WorldViewProjMatrix;
		QuadMesh = Renderer.RenderShapes.UnsignedQuad;
		ScissorScaling = uICanvas.ControlScaling;
		MeshCache.BeginFrame(Renderer);
		TextCache.BeginFrame(Renderer);
		Renderer.SetShaderState(context, in ShaderState.Overlay, force: true);
		RenderControl(uIControl, Vector3.Zero);
		return true;
	}

	public void RenderControl(UIControl control, in Vector3 offset, float alpha = 1f)
	{
		if (!control.Visible)
		{
			return;
		}
		alpha *= control.Alpha;
		Vector3 cpos = control.Position + control.Offset + offset;
		UIText uIText = control as UIText;
		Mesh mesh = control.Mesh;
		bool flag = uIText != null || mesh != null;
		if (control.DrawBacking | flag)
		{
			Matrix4x4 m = WorldViewProj;
			Vector4 f = new Vector4(cpos, 1f);
			Vector4 f2 = new Vector4(control.Size, 0f);
			Texture texture = control.Texture;
			RenderableTexture t = ((texture != null) ? Renderer.RenderableCache.GetRenderableTexture(texture) : null);
			uint u = (uint)((Texture.Update(t) == ShaderTextureStatus.Loaded) ? control.TextureMode : UITextureMode.None);
			if (control.UseTransform)
			{
				m = Matrix4x4.CreateTranslation(-cpos);
				m *= control.Transform;
				m *= Matrix4x4.CreateTranslation(cpos);
				m *= WorldViewProj;
			}
			UIVars.WorldViewProj.Set(ref m);
			UIVars.ControlPosition.Set(ref f);
			UIVars.ControlSize.Set(ref f2);
			UIVars.BackColour.Set(ref control.BackColour);
			UIVars.GradColourX.Set(ref control.GradColourX);
			UIVars.GradColourY.Set(ref control.GradColourY);
			UIVars.TextureUVOffsetScale.Set(ref control.TextureUVOffsetScale);
			UIVars.TextureThreshMinMax.Set(ref control.TextureThreshMinMax);
			UIVars.TextureMode.Set(u);
			UIVars.FinalAlpha.Set(alpha);
			if (control.DrawBacking)
			{
				SetCurrentPass(Context, MainPass);
				SetInputLayout(Context, QuadMesh.VertexLayout);
				QuadMesh.Render(Context);
			}
		}
		UIControl[] childrenArr = control.ChildrenArr;
		if ((childrenArr != null) | flag)
		{
			bool clipChildren = control.ClipChildren;
			if (clipChildren)
			{
				SetScissorRect(in control.Size, in cpos);
				if (!IsScissorValid())
				{
					UndoScissorRect();
					return;
				}
			}
			if (mesh != null)
			{
				RenderMesh(mesh);
			}
			if (uIText != null)
			{
				RenderText(uIText);
			}
			if (childrenArr != null)
			{
				for (int i = 0; i < childrenArr.Length; i++)
				{
					RenderControl(childrenArr[i], in cpos, alpha);
				}
			}
			if (clipChildren)
			{
				UndoScissorRect();
			}
		}
		UIControl[] keepCachedArr = control.KeepCachedArr;
		if (keepCachedArr != null)
		{
			for (int j = 0; j < keepCachedArr.Length; j++)
			{
				KeepCached(keepCachedArr[j]);
			}
		}
	}

	private void RenderMesh(Mesh mesh)
	{
		RenderableMesh renderableMesh = GetMeshEntry(mesh)?.Mesh;
		if (renderableMesh != null)
		{
			SetCurrentPass(Context, MainPass);
			SetInputLayout(Context, renderableMesh.VertexLayout);
			renderableMesh.Render(Context);
		}
	}

	private void RenderText(UIText control)
	{
		if (control.Font == null || string.IsNullOrEmpty(control.Text))
		{
			return;
		}
		TextCacheEntry textEntry = GetTextEntry(control);
		if (textEntry == null || textEntry.Buffer == null)
		{
			return;
		}
		Texture texture = control.Font.Texture;
		RenderableTexture t = ((texture != null) ? Renderer.RenderableCache.GetRenderableTexture(texture) : null);
		if (Texture.Update(t) == ShaderTextureStatus.Loaded)
		{
			Context.InputAssembler.PrimitiveTopology = PrimitiveTopology.PointList;
			Context.InputAssembler.SetVertexBuffers(0, new VertexBufferBinding(textEntry.Buffer, TextVertexStride, 0));
			Context.InputAssembler.SetIndexBuffer(null, Format.R16_UInt, 0);
			if (control.TextShadow)
			{
				float textShadowBlur = control.TextShadowBlur;
				Vector2 f = new Vector2(0.5f - control.TextShadowWidth) + new Vector2(0f - textShadowBlur, textShadowBlur);
				UITextVars.TextColour.Set(ref control.TextShadowColour);
				UITextVars.TextOffset.Set(ref control.TextShadowOffset);
				UITextVars.TextThreshMinMax.Set(ref f);
				SetCurrentPass(Context, TextPass);
				SetInputLayout(Context, TextVertexLayout);
				Context.Draw(textEntry.CharCount, 0);
			}
			UITextVars.TextColour.Set(ref control.ForeColour);
			UITextVars.TextOffset.Set(ref control.TextOffset);
			UITextVars.TextThreshMinMax.Set(ref control.TextThresholds);
			SetCurrentPass(Context, TextPass);
			SetInputLayout(Context, TextVertexLayout);
			Context.Draw(textEntry.CharCount, 0);
		}
	}

	private void KeepCached(UIControl control)
	{
		if (control == null)
		{
			return;
		}
		Texture texture = control.Texture;
		if (texture != null)
		{
			Renderer.RenderableCache.GetRenderableTexture(texture);
		}
		UIControl[] childrenArr = control.ChildrenArr;
		if (childrenArr != null)
		{
			for (int i = 0; i < childrenArr.Length; i++)
			{
				KeepCached(childrenArr[i]);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void SetScissorRect(in Vector3 csiz, in Vector3 cpos)
	{
		float scissorScaling = ScissorScaling;
		int num = (int)MathF.Round(cpos.X * scissorScaling);
		int num2 = (int)MathF.Round(cpos.Y * scissorScaling);
		int num3 = num + (int)(csiz.X * scissorScaling);
		int num4 = num2 + (int)(csiz.Y * scissorScaling);
		if (ScissorStack.Count > 0)
		{
			ScissorRect scissorRect = ScissorStack.Peek();
			num = Math.Max(num, scissorRect.Left);
			num2 = Math.Max(num2, scissorRect.Top);
			num3 = Math.Min(num3, scissorRect.Right);
			num4 = Math.Min(num4, scissorRect.Bottom);
		}
		Context.Rasterizer.State = Renderer.RenderStates.RSSolidScissor;
		Context.Rasterizer.SetScissorRectangle(num, num2, num3, num4);
		ScissorStack.Push(new ScissorRect
		{
			Left = num,
			Top = num2,
			Right = num3,
			Bottom = num4
		});
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void UndoScissorRect()
	{
		ScissorStack.Pop();
		if (ScissorStack.Count > 0)
		{
			ScissorRect scissorRect = ScissorStack.Peek();
			Context.Rasterizer.State = Renderer.RenderStates.RSSolidScissor;
			Context.Rasterizer.SetScissorRectangle(scissorRect.Left, scissorRect.Top, scissorRect.Right, scissorRect.Bottom);
		}
		else
		{
			Context.Rasterizer.State = Renderer.RenderStates.RSSolid;
			Context.Rasterizer.SetScissorRectangle(0, 0, 0, 0);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private bool IsScissorValid()
	{
		if (ScissorStack.Count == 0)
		{
			return true;
		}
		ScissorRect scissorRect = ScissorStack.Peek();
		if (scissorRect.Left >= scissorRect.Right)
		{
			return false;
		}
		if (scissorRect.Top >= scissorRect.Bottom)
		{
			return false;
		}
		return true;
	}

	private MeshCacheEntry GetMeshEntry(Mesh mesh)
	{
		MeshCacheEntry item = MeshCache.TryGetItem(in mesh);
		bool flag = false;
		if (item != null && mesh.UpdateThisFrame)
		{
			item.Dispose();
			mesh.UpdateThisFrame = false;
			flag = true;
		}
		if (flag || item == null)
		{
			if (mesh.VertexCount == 0)
			{
				return null;
			}
			if (mesh.VertexData == null)
			{
				return null;
			}
			if (item == null)
			{
				item = new MeshCacheEntry();
				MeshCache.AddItem(in mesh, in item);
			}
			RenderableMesh renderableMesh = new RenderableMesh();
			renderableMesh.Init(null, mesh);
			renderableMesh.Load(Device);
			item.Mesh = renderableMesh;
		}
		return item;
	}

	private TextCacheEntry GetTextEntry(UIText control)
	{
		TextCacheEntry item = TextCache.TryGetItem(in control);
		bool flag = false;
		if ((control.LanguageChanged() || control.TextUpdate) && item != null)
		{
			item.Dispose();
			control.TextUpdate = false;
			flag = true;
		}
		if (flag || item == null)
		{
			int num = control.LayoutChars(TextCharBuffer);
			int num2 = num * TextVertexStride;
			if (num2 == 0)
			{
				return null;
			}
			if (item == null)
			{
				item = new TextCacheEntry();
				TextCache.AddItem(in control, in item);
			}
			item.Buffer = SharpDX.Direct3D11.Buffer.Create(Device, BindFlags.VertexBuffer, TextCharBuffer, num2);
			item.CharCount = num;
		}
		return item;
	}
}
