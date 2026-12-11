using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

public class ClaimsMapLayer : MapLayer
{
	public AccessLayer _acslayer;

	private ICoreClientAPI capi;

	private ClaimMapConfig config;

	private MeshRef? quadModel;

	private MeshRef? lineRectModel;

	private MeshRef? ShtrihModel;

	private Matrixf mvMat = new Matrixf();

	private Vec2f v1 = new Vec2f();

	private Vec2f v2 = new Vec2f();

	private Vec3d _wPos1 = new Vec3d();

	private Vec3d _wPos2 = new Vec3d();

	private const int MaxPlayersInTooltip = 25;

	private ClaimsMapMod mod;

	private HashSet<string> _seenAreas = new HashSet<string>();

	private HashSet<LandClaim> _seenClaims = new HashSet<LandClaim>();

	private BlockPos _spawnOffset = new BlockPos(0, 0, 0);

	private float _ownClaimR = 1f;

	private float _ownClaimG = 1f;

	private float _ownClaimB = 1f;

	private static readonly FieldInfo? _snapToPlayerField = typeof(GuiElementMap).GetField("snapToPlayer", BindingFlags.Instance | BindingFlags.NonPublic);

	public override string Title => "Land Claims";

	public override string LayerGroupCode => "claims";

	public override EnumMapAppSide DataSide => EnumMapAppSide.Client;

	public override bool RequireChunkLoaded => false;

	public ClaimsMapLayer(ICoreAPI api, IWorldMapManager mapSink)
		: base(api, mapSink)
	{
		capi = (ICoreClientAPI)api;
		mod = api.ModLoader.GetModSystem<ClaimsMapMod>();
		config = mod.Config;
		base.Active = config.DefaultState;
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
		if (!TryParseHexColor(config.OwnClaimColor, out _ownClaimR, out _ownClaimG, out _ownClaimB))
		{
			_ownClaimR = 0.8f;
			_ownClaimG = 0.8f;
			_ownClaimB = 0.8f;
		}
	}

	public override void Dispose()
	{
		quadModel?.Dispose();
		quadModel = null;
		lineRectModel?.Dispose();
		lineRectModel = null;
	}

	public override void Render(GuiElementMap mapElem, float dt)
	{
		if (!base.Active || quadModel == null || lineRectModel == null || config.Disabled || (!config.ShowOnMinimap && IsMiniMap(mapElem)))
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
		string playerUID = capi.World.Player.PlayerUID;
		foreach (LandClaim item in all)
		{
			if (item.OwnedByPlayerUid == null || (config.ShowOnlyOwnClaims && item.OwnedByPlayerUid != playerUID))
			{
				continue;
			}
			string ownerKey = item.LastKnownOwnerName ?? "unknown";
			bool allowUseEveryone = item.AllowUseEveryone;
			float r = 0f;
			float g = 0f;
			float b = 0f;
			if (config.ShowOwnClaimHighlighted && item.OwnedByPlayerUid == playerUID)
			{
				r = _ownClaimR;
				g = _ownClaimG;
				b = _ownClaimB;
			}
			else if (!General.AccessMode)
			{
				GetOwnerBaseColor(ownerKey, out r, out g, out b);
			}
			else if (item.TestPlayerAccess(capi.World.Player, EnumBlockAccessFlags.BuildOrBreak) != EnumPlayerAccessResult.Denied)
			{
				TryParseHexColor(General.AllCol, out r, out g, out b);
			}
			else if (allowUseEveryone)
			{
				TryParseHexColor(General.EveryUseCol, out r, out g, out b);
			}
			else if (item.TestPlayerAccess(capi.World.Player, EnumBlockAccessFlags.Use) != EnumPlayerAccessResult.Denied)
			{
				TryParseHexColor(General.UseCol, out r, out g, out b);
			}
			else if (item.TestPlayerAccess(capi.World.Player, EnumBlockAccessFlags.Traverse) != EnumPlayerAccessResult.Denied)
			{
				TryParseHexColor(General.TravCol, out r, out g, out b);
			}
			else
			{
				TryParseHexColor(General.NoneCol, out r, out g, out b);
			}
			Vec4f value = new Vec4f(r, g, b, config.FillAlpha);
			Vec4f value2 = new Vec4f(r, g, b, config.BorderAlpha);
			foreach (Cuboidi area in item.Areas)
			{
				_wPos1.X = area.X1;
				_wPos1.Y = 0.0;
				_wPos1.Z = area.Z1;
				_wPos2.X = area.X2;
				_wPos2.Y = 0.0;
				_wPos2.Z = area.Z2;
				mapElem.TranslateWorldPosToViewPos(_wPos1, ref v1);
				mapElem.TranslateWorldPosToViewPos(_wPos2, ref v2);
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
					float y = (float)(renderY + (double)(num9 + num10) * 0.5);
					float x2 = (num8 - num7) * 0.5f;
					float y2 = (num10 - num9) * 0.5f;
					engineShader.Uniform("rgbaIn", value);
					mvMat.Set(capi.Render.CurrentModelviewMatrix).Translate(x, y, 50f).Scale(x2, y2, 0f);
					engineShader.UniformMatrix("modelViewMatrix", mvMat.Values);
					capi.Render.RenderMesh(quadModel);
					engineShader.Uniform("rgbaIn", value2);
					mvMat.Set(capi.Render.CurrentModelviewMatrix).Translate(x, y, 51f).Scale(x2, y2, 0f);
					engineShader.UniformMatrix("modelViewMatrix", mvMat.Values);
					capi.Render.RenderMesh(lineRectModel);
				}
			}
		}
	}

	public override void OnMouseMoveClient(MouseEvent args, GuiElementMap mapElem, StringBuilder hoverText)
	{
		if (!base.Active || config.Disabled)
		{
			return;
		}
		List<LandClaim> all = capi.World.Claims.All;
		if (all.Count == 0)
		{
			return;
		}
		float num = (float)args.X - (float)mapElem.Bounds.renderX;
		float num2 = (float)args.Y - (float)mapElem.Bounds.renderY;
		string playerUID = capi.World.Player.PlayerUID;
		_seenAreas.Clear();
		_seenClaims.Clear();
		mod.RefreshNames();
		for (int i = 0; i < all.Count; i++)
		{
			LandClaim landClaim = all[i];
			if (landClaim.OwnedByPlayerUid == null || (config.ShowOnlyOwnClaims && landClaim.OwnedByPlayerUid != playerUID))
			{
				continue;
			}
			for (int j = 0; j < landClaim.Areas.Count; j++)
			{
				Cuboidi cuboidi = landClaim.Areas[j];
				_wPos1.X = cuboidi.X1;
				_wPos1.Y = 0.0;
				_wPos1.Z = cuboidi.Z1;
				_wPos2.X = cuboidi.X2 + 1;
				_wPos2.Y = 0.0;
				_wPos2.Z = cuboidi.Z2 + 1;
				mapElem.TranslateWorldPosToViewPos(_wPos1, ref v1);
				mapElem.TranslateWorldPosToViewPos(_wPos2, ref v2);
				float num3 = Math.Min(v1.X, v2.X);
				float num4 = Math.Max(v1.X, v2.X);
				float num5 = Math.Min(v1.Y, v2.Y);
				float num6 = Math.Max(v1.Y, v2.Y);
				if (num < num3 || num > num4 || num2 < num5 || num2 > num6)
				{
					continue;
				}
				string item = i + ":" + (landClaim.OwnedByPlayerUid ?? landClaim.LastKnownOwnerName ?? "?") + ":" + j;
				if (_seenAreas.Add(item))
				{
					hoverText.Append('[').Append(landClaim.LastKnownOwnerName ?? "Unknown").Append(']');
					if (config.ShowClaimDescription && !string.IsNullOrWhiteSpace(landClaim.Description))
					{
						hoverText.Append(' ').Append(landClaim.Description);
					}
					hoverText.AppendLine();
					if (config.ShowCoordinates)
					{
						int value = cuboidi.X1 - _spawnOffset.X;
						int value2 = cuboidi.Z1 - _spawnOffset.Z;
						int value3 = cuboidi.X2 - _spawnOffset.X;
						int value4 = cuboidi.Z2 - _spawnOffset.Z;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(17, 6, hoverText);
						handler.AppendLiteral("  (");
						handler.AppendFormatted(value);
						handler.AppendLiteral(", ");
						handler.AppendFormatted(cuboidi.Y1);
						handler.AppendLiteral(", ");
						handler.AppendFormatted(value2);
						handler.AppendLiteral(") → (");
						handler.AppendFormatted(value3);
						handler.AppendLiteral(", ");
						handler.AppendFormatted(cuboidi.Y2);
						handler.AppendLiteral(", ");
						handler.AppendFormatted(value4);
						handler.AppendLiteral(")");
						hoverText.AppendLine(ref handler);
					}
					if (config.ShowPermissions && _seenClaims.Add(landClaim))
					{
						AppendPermissions(landClaim, hoverText);
					}
				}
			}
		}
	}

	private void AppendPermissions(LandClaim claim, StringBuilder hoverText)
	{
		if (claim.PermittedPlayerGroupIds != null)
		{
			bool flag = false;
			foreach (KeyValuePair<int, EnumBlockAccessFlags> permittedPlayerGroupId in claim.PermittedPlayerGroupIds)
			{
				if (permittedPlayerGroupId.Value != EnumBlockAccessFlags.None)
				{
					if (!flag)
					{
						hoverText.Append("  ").AppendLine(Lang.Get("claimsobserver-allowed-groups"));
						flag = true;
					}
					hoverText.Append("    ").Append(mod.GroupName(permittedPlayerGroupId.Key)).Append(" — ")
						.AppendLine(FormatAccessFlags(permittedPlayerGroupId.Value));
				}
			}
		}
		if (claim.PermittedPlayerUids != null)
		{
			int num = 0;
			int num2 = 0;
			foreach (KeyValuePair<string, EnumBlockAccessFlags> permittedPlayerUid in claim.PermittedPlayerUids)
			{
				if (permittedPlayerUid.Value == EnumBlockAccessFlags.None)
				{
					continue;
				}
				num2++;
				if (num < 25)
				{
					if (num == 0)
					{
						hoverText.Append("  ").AppendLine(Lang.Get("claimsobserver-allowed-players"));
					}
					num++;
					hoverText.Append("    ").Append(mod.PlayerName(permittedPlayerUid.Key, claim)).Append(" — ")
						.AppendLine(FormatAccessFlags(permittedPlayerUid.Value));
				}
			}
			if (num2 > num)
			{
				hoverText.Append("    ").AppendLine(Lang.Get("claimsobserver-more", num2 - num));
			}
		}
		EnumBlockAccessFlags enumBlockAccessFlags = EnumBlockAccessFlags.None;
		if (claim.AllowUseEveryone)
		{
			enumBlockAccessFlags |= EnumBlockAccessFlags.Use;
		}
		if (claim.AllowTraverseEveryone)
		{
			enumBlockAccessFlags |= EnumBlockAccessFlags.Traverse;
		}
		if (enumBlockAccessFlags != EnumBlockAccessFlags.None)
		{
			hoverText.Append("  ").Append(Lang.Get("claimsobserver-everyone")).Append(" — ")
				.AppendLine(FormatAccessFlags(enumBlockAccessFlags));
		}
	}

	private static bool IsMiniMap(GuiElementMap mapElem)
	{
		object obj = _snapToPlayerField?.GetValue(mapElem);
		if (obj is bool)
		{
			return (bool)obj;
		}
		return false;
	}

	internal static string FormatAccessFlags(EnumBlockAccessFlags flags)
	{
		if ((flags & EnumBlockAccessFlags.BuildOrBreak) != EnumBlockAccessFlags.None)
		{
			return Lang.Get("claimsobserver-perm-all");
		}
		if ((flags & EnumBlockAccessFlags.Use) != EnumBlockAccessFlags.None)
		{
			return Lang.Get("claimsobserver-perm-use");
		}
		return Lang.Get("claimsobserver-perm-traverse");
	}

	private static bool TryParseHexColor(string? hex, out float r, out float g, out float b)
	{
		r = (g = (b = 0f));
		if (string.IsNullOrWhiteSpace(hex))
		{
			return false;
		}
		string text = hex.TrimStart('#');
		if (text.Length != 6)
		{
			return false;
		}
		if (!int.TryParse(text.Substring(0, 2), NumberStyles.HexNumber, null, out var result))
		{
			return false;
		}
		if (!int.TryParse(text.Substring(2, 2), NumberStyles.HexNumber, null, out var result2))
		{
			return false;
		}
		if (!int.TryParse(text.Substring(4, 2), NumberStyles.HexNumber, null, out var result3))
		{
			return false;
		}
		r = (float)result / 255f;
		g = (float)result2 / 255f;
		b = (float)result3 / 255f;
		return true;
	}

	private static void GetOwnerBaseColor(string ownerKey, out float r, out float g, out float b)
	{
		uint num = 2166136261u;
		uint num2 = 2166136261u;
		for (int i = 0; i < ownerKey.Length; i++)
		{
			byte b2 = (byte)ownerKey[i];
			num *= 328514948;
			num ^= b2;
			num2 *= 221669321;
			num2 ^= b2;
		}
		float h = (float)(num % 360) / 360f;
		float s = 0.8f + (float)(num2 % 51) / 255f;
		float v = 0.9f + (float)(num2 % 26) / 255f;
		(b, g, r) = HsvToRgb(h, s, v);
	}

	private static (float, float, float) HsvToRgb(float h, float s, float v)
	{
		if (s == 0f)
		{
			return (v, v, v);
		}
		float num = h * 6f;
		int num2 = (int)Math.Floor(num);
		float num3 = num - (float)num2;
		float num4 = v * (1f - s);
		float num5 = v * (1f - s * num3);
		float num6 = v * (1f - s * (1f - num3));
		float item;
		float item2;
		float item3;
		switch (num2)
		{
		case 0:
			item = v;
			item2 = num6;
			item3 = num4;
			break;
		case 1:
			item = num5;
			item2 = v;
			item3 = num4;
			break;
		case 2:
			item = num4;
			item2 = v;
			item3 = num6;
			break;
		case 3:
			item = num4;
			item2 = num5;
			item3 = v;
			break;
		case 4:
			item = num6;
			item2 = num4;
			item3 = v;
			break;
		default:
			item = v;
			item2 = num4;
			item3 = num5;
			break;
		}
		return (item, item2, item3);
	}
}
