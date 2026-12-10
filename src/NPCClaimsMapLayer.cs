using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

public class NPCClaimsMapLayer : MapLayer
{
	private ICoreClientAPI capi;

	private ClaimMapConfig config;

	private MeshRef? quadModel;

	private MeshRef? lineRectModel;

	private Matrixf mvMat = new Matrixf();

	private Vec2f v1 = new Vec2f();

	private Vec2f v2 = new Vec2f();

	private Vec3d _wPos1 = new Vec3d();

	private Vec3d _wPos2 = new Vec3d();

	private BlockPos _spawnOffset = new BlockPos(0, 0, 0);

	public override string Title => "NPC Land Claims";

	public override string LayerGroupCode => "npcclaims";

	public override EnumMapAppSide DataSide => EnumMapAppSide.Client;

	public override bool RequireChunkLoaded => false;

	public NPCClaimsMapLayer(ICoreAPI api, IWorldMapManager mapSink)
		: base(api, mapSink)
	{
		capi = (ICoreClientAPI)api;
		config = api.ModLoader.GetModSystem<ClaimsMapMod>().Config;
		base.Active = false;
	}

	public override void OnMapOpenedClient()
	{
		if (quadModel == null)
		{
			quadModel = capi.Render.UploadMesh(QuadMeshUtil.GetQuad());
		}
		if (lineRectModel == null)
		{
			lineRectModel = capi.Render.UploadMesh(LineMeshUtil.GetRectangle(-1));
		}
		_spawnOffset = capi.World.DefaultSpawnPosition.AsBlockPos;
	}

	public override void Dispose()
	{
		quadModel?.Dispose();
		quadModel = null;
		lineRectModel?.Dispose();
		lineRectModel = null;
	}

	private void ProjectArea(GuiElementMap mapElem, Cuboidi area)
	{
		_wPos1.X = area.X1;
		_wPos1.Z = area.Z1;
		_wPos2.X = area.X2;
		_wPos2.Z = area.Z2;
		mapElem.TranslateWorldPosToViewPos(_wPos1, ref v1);
		mapElem.TranslateWorldPosToViewPos(_wPos2, ref v2);
	}

	public override void OnMouseMoveClient(MouseEvent args, GuiElementMap mapElem, StringBuilder hoverText)
	{
		if (!Active || config.Disabled)
		{
			return;
		}

		float x = args.X - (float)mapElem.Bounds.renderX;
		float y = args.Y - (float)mapElem.Bounds.renderY;
		foreach (LandClaim claim in capi.World.Claims.All)
		{
			if (claim.OwnedByPlayerUid != null)
			{
				continue;
			}
			foreach (Cuboidi area in claim.Areas)
			{
				ProjectArea(mapElem, area);
				if (x < Math.Min(v1.X, v2.X) || x > Math.Max(v1.X, v2.X)
					|| y < Math.Min(v1.Y, v2.Y) || y > Math.Max(v1.Y, v2.Y))
				{
					continue;
				}

				string owner = claim.LastKnownOwnerName;
				hoverText.Append('[').Append(string.IsNullOrWhiteSpace(owner) ? "NPC" : Lang.Get(owner)).Append(']');
				if (config.ShowClaimDescription && !string.IsNullOrWhiteSpace(claim.Description) && claim.Description != owner)
				{
					hoverText.Append(' ').Append(claim.Description);
				}
				hoverText.AppendLine();
				if (config.ShowCoordinates)
				{
					hoverText.AppendLine($"  ({area.X1 - _spawnOffset.X}, {area.Y1}, {area.Z1 - _spawnOffset.Z}) → ({area.X2 - _spawnOffset.X}, {area.Y2}, {area.Z2 - _spawnOffset.Z})");
				}
				break;
			}
		}
	}

	public override void Render(GuiElementMap mapElem, float dt)
	{
		if (!base.Active || quadModel == null || lineRectModel == null)
		{
			return;
		}
		List<LandClaim> all = capi.World.Claims.All;
		if (all.Count == 0)
		{
			return;
		}
		IShaderProgram engineShader = capi.Render.GetEngineShader(EnumShaderProgram.Gui);
		engineShader.UniformMatrix("projectionMatrix", capi.Render.CurrentProjectionMatrix);
		engineShader.Uniform("extraGlow", 0);
		engineShader.Uniform("applyColor", 0);
		engineShader.Uniform("noTexture", 1f);
		capi.Render.GlToggleBlend(blend: true);
		double renderX = mapElem.Bounds.renderX;
		double renderY = mapElem.Bounds.renderY;
		foreach (LandClaim item in all)
		{
			if (item.OwnedByPlayerUid != null)
			{
				continue;
			}
			float y = 0.8f;
			float z = 0f;
			Vec4f value = new Vec4f(0f, y, z, config.FillAlpha);
			Vec4f value2 = new Vec4f(0f, y, z, config.BorderAlpha);
			foreach (Cuboidi area in item.Areas)
			{
				ProjectArea(mapElem, area);
				float num = Math.Min(v1.X, v2.X);
				float num2 = Math.Max(v1.X, v2.X);
				float num3 = Math.Min(v1.Y, v2.Y);
				float num4 = Math.Max(v1.Y, v2.Y);
				double innerWidth = mapElem.Bounds.InnerWidth;
				double innerHeight = mapElem.Bounds.InnerHeight;
				if (!(num2 < -2f) && !(num4 < -2f) && !((double)num > innerWidth + 2.0) && !((double)num3 > innerHeight + 2.0))
				{
					float num5 = (float)innerWidth * 2f;
					float num6 = (float)innerHeight * 2f;
					float num7 = Math.Max(num, 0f - num5);
					float num8 = Math.Min(num2, (float)innerWidth + num5);
					float num9 = Math.Max(num3, 0f - num6);
					float num10 = Math.Min(num4, (float)innerHeight + num6);
					float x = (float)(renderX + (double)(num7 + num8) * 0.5);
					float y2 = (float)(renderY + (double)(num9 + num10) * 0.5);
					float x2 = (num8 - num7) * 0.5f;
					float y3 = (num10 - num9) * 0.5f;
					engineShader.Uniform("rgbaIn", value);
					mvMat.Set(capi.Render.CurrentModelviewMatrix).Translate(x, y2, 50f).Scale(x2, y3, 0f);
					engineShader.UniformMatrix("modelViewMatrix", mvMat.Values);
					capi.Render.RenderMesh(quadModel);
					engineShader.Uniform("rgbaIn", value2);
					mvMat.Set(capi.Render.CurrentModelviewMatrix).Translate(x, y2, 51f).Scale(x2, y3, 0f);
					engineShader.UniformMatrix("modelViewMatrix", mvMat.Values);
					capi.Render.RenderMesh(lineRectModel);
				}
			}
		}
	}
}
