using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

public class ClaimsMapMod : ModSystem
{
	private AccessLayer _accessLayer;

	private ClaimsMapLayer _claimsMapLayer;

	private ICoreClientAPI capi;

	private List<LandClaim> claims;

	private bool show;

	private long timerForUpdateClaimRadar;

	private long countShowClaim;

	private float _ownClaimR = 1f;

	private float _ownClaimG = 1f;

	private float _ownClaimB = 1f;

	private const string NavigatorNamesFile = "claimnavigator-names.json";

	private Dictionary<string, string> liveNames = new Dictionary<string, string>();

	private Dictionary<string, string> navigatorNames = new Dictionary<string, string>();

	private List<LandClaim> namesBuiltFor;

	private int namesBuiltCount = -1;

	private DateTime navigatorNamesStamp;

	private long navigatorNamesCheckedMs;

	public ClaimMapConfig Config { get; private set; } = new ClaimMapConfig();

	public override bool ShouldLoad(EnumAppSide side)
	{
		return true;
	}

	public override void StartClientSide(ICoreClientAPI api)
	{
		capi = api;
		General.AccessMode = false;
		api.Input.RegisterHotKey("showClaims", Lang.Get("claimsobserver-hotkey-showclaims"), GlKeys.Y, HotkeyType.GUIOrOtherControls);
		api.Input.SetHotKeyHandler("showClaims", OnOffClaimRadar);
		TryCreateCommand("findclaims")?.WithDescription(Lang.Get("claimsobserver-cmd-findclaims")).WithArgs(api.ChatCommands.Parsers.Word("playername")).HandleWith(OnFindClaims);
		TryCreateCommand("claimaccess")?.WithDescription(Lang.Get("claimsobserver-cmd-claimaccess")).WithArgs(api.ChatCommands.Parsers.OptionalWord("playername")).HandleWith(OnClaimAccess);
		TryCreateCommand("accessmode")?.WithDescription(Lang.Get("claimsobserver-cmd-accessmode")).HandleWith(OnAccessModeClaims);
		api.ModLoader.GetModSystem<WorldMapManager>();
		claims = new List<LandClaim>();
		capi.RegisterLinkProtocol("claimsobserver", delegate(LinkTextComponent url)
		{
			string text = "claimsobserver://goto:";
			string value = "claimsobserver://tpto:";
			if (url.Href.StartsWith(text))
			{
				string[] array = url.Href.Substring(text.Length).Split(',');
				if (array.Length == 3 && int.TryParse(array[0], out var result) && int.TryParse(array[1], out var result2) && int.TryParse(array[2], out var result3))
				{
					new Vec3i(result, result2, result3);
					capi.ModLoader.GetModSystem<WorldMapManager>().worldMapDlg.TryOpen();
					capi.ModLoader.GetModSystem<WorldMapManager>().worldMapDlg.Open(EnumDialogType.Dialog);
					if (capi.ModLoader.GetModSystem<WorldMapManager>().worldMapDlg.SingleComposer.GetElement("mapElem") is GuiElementMap guiElementMap)
					{
						BlockPos asBlockPos = new Vec3i(result, result2, result3).AsBlockPos;
						guiElementMap.CenterMapTo(asBlockPos);
					}
					else
					{
						capi.TriggerChatMessage(Lang.Get("claimsobserver-map-failed"));
					}
				}
			}
			else if (url.Href.StartsWith(value))
			{
				string[] array2 = url.Href.Substring(text.Length).Split(',');
				if (array2.Length == 3 && int.TryParse(array2[0], out var result4) && int.TryParse(array2[1], out var result5) && int.TryParse(array2[2], out var result6))
				{
					new Vec3i(result4, result5, result6);
					capi.SendChatMessage($"/tp {result4} {result5} {result6}");
				}
			}
		});
		string path = Path.Combine(GamePaths.ModConfig, "claimobserver.json");
		if (!File.Exists(path))
		{
			GamePaths.EnsurePathExists(GamePaths.ModConfig);
			File.WriteAllText(path, "{\n  // --- Toggles ---\n  // When true, the mod does nothing.\n  \"Disabled\": false,\n  // Default state of Claims Map layer.\n  \"DefaultState\": false,\n  // Custom colour for owned claims.\n  \"ShowOwnClaimHighlighted\": true,\n  // When true, only your own claims are rendered. All other player claims are hidden.\n  \"ShowOnlyOwnClaims\": false,\n  // Draw claim overlays on the minimap as well as the world map.\n  \"ShowOnMinimap\": true,\n  // Show claim co-ordinates in tooltip.\n  \"ShowCoordinates\": true,\n  // Show title for the claim in tooltip.\n  \"ShowClaimDescription\": true,\n  // Show permissions for Groups, Players & Public in tooltip.\n  \"ShowPermissions\": true,\n\n  // --- Colours & opacity ---\n  // Hex colour for your own claims when ShowOwnClaimHighlighted is true.\n  \"OwnClaimColor\": \"#FFFFFF\",\n  // Opacity of the filled rectangle over each claim area.\n  \"FillAlpha\": 0.20,\n  // Opacity of the border rectangle over each claim area.\n  \"BorderAlpha\": 0.90\n}");
		}
		Config = capi.LoadModConfig<ClaimMapConfig>("claimobserver.json") ?? new ClaimMapConfig();
		capi.ModLoader.GetModSystem<WorldMapManager>().RegisterMapLayer<ClaimsMapLayer>("claims", 1.1);
		capi.ModLoader.GetModSystem<WorldMapManager>().RegisterMapLayer<AccessLayer>("accessclaims", 1.2);
		capi.ModLoader.GetModSystem<WorldMapManager>().RegisterMapLayer<NPCClaimsMapLayer>("npcclaims", 1.3);
	}

	public void RefreshNames()
	{
		List<LandClaim> list = capi.World.Claims?.All;
		if (list != null && (list != namesBuiltFor || list.Count != namesBuiltCount))
		{
			namesBuiltFor = list;
			namesBuiltCount = list.Count;
			liveNames.Clear();
			LandClaim[] array = list.ToArray();
			foreach (LandClaim landClaim in array)
			{
				if (landClaim == null)
				{
					continue;
				}
				if (landClaim.PermittedPlayerLastKnownPlayerName != null)
				{
					foreach (KeyValuePair<string, string> item in landClaim.PermittedPlayerLastKnownPlayerName)
					{
						if (!string.IsNullOrWhiteSpace(item.Value) && item.Value != item.Key)
						{
							liveNames[item.Key] = item.Value;
						}
					}
				}
				if (landClaim.OwnedByPlayerUid != null && landClaim.LastKnownOwnerName != null && landClaim.LastKnownOwnerName.StartsWith("Player "))
				{
					liveNames[landClaim.OwnedByPlayerUid] = landClaim.LastKnownOwnerName.Substring("Player ".Length);
				}
			}
		}
		long elapsedMilliseconds = capi.ElapsedMilliseconds;
		if (navigatorNamesCheckedMs != 0L && elapsedMilliseconds - navigatorNamesCheckedMs < 5000)
		{
			return;
		}
		navigatorNamesCheckedMs = elapsedMilliseconds;
		try
		{
			string path = Path.Combine(GamePaths.ModConfig, "claimnavigator-names.json");
			if (File.Exists(path))
			{
				DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(path);
				if (lastWriteTimeUtc != navigatorNamesStamp)
				{
					navigatorNamesStamp = lastWriteTimeUtc;
					navigatorNames = capi.LoadModConfig<Dictionary<string, string>>("claimnavigator-names.json") ?? new Dictionary<string, string>();
				}
			}
		}
		catch (Exception)
		{
		}
	}

	public string PlayerName(string uid, LandClaim claim)
	{
		if (claim?.PermittedPlayerLastKnownPlayerName != null && claim.PermittedPlayerLastKnownPlayerName.TryGetValue(uid, out var value) && !string.IsNullOrWhiteSpace(value))
		{
			return value;
		}
		if (liveNames.TryGetValue(uid, out value) || navigatorNames.TryGetValue(uid, out value))
		{
			return value;
		}
		return capi.World.PlayerByUid(uid)?.PlayerName ?? uid;
	}

	public string GroupName(int groupId)
	{
		PlayerGroupMembership playerGroupMembership = capi.World.Player?.GetGroup(groupId);
		if (playerGroupMembership == null)
		{
			return Lang.Get("claimsobserver-group-unknown", groupId);
		}
		return playerGroupMembership.GroupName;
	}

	private IChatCommand TryCreateCommand(string name)
	{
		try
		{
			return capi.ChatCommands.Create(name);
		}
		catch (Exception ex)
		{
			capi.Logger.Warning("[GenericK] Команда " + name + " не зарегистрирована: " + ex.Message);
			return null;
		}
	}

	private TextCommandResult OnFindClaims(TextCommandCallingArgs args)
	{
		string text = "Player " + (string)args.Parsers[0].GetValue();
		Vec3i vec3i = new Vec3i(capi.World.DefaultSpawnPosition.AsBlockPos.X, 0, capi.World.DefaultSpawnPosition.AsBlockPos.Z);
		bool flag = false;
		foreach (LandClaim item in capi.World.Claims.All.ToList())
		{
			if (item.LastKnownOwnerName == text)
			{
				flag = true;
				Vec3i vec3i2 = item.Center.ToVec3i() - vec3i;
				BlockPos center = item.Center;
				capi.TriggerChatMessage(Lang.Get("claimsobserver-findclaims-entry", Escape(text), Escape(item.Description ?? "")) + $" <a href=\"claimsobserver://goto:{center.X},{center.Y},{center.Z}\"> ({vec3i2.X} {vec3i2.Y} {vec3i2.Z}) </a> <a href=\"claimsobserver://tpto:{vec3i2.X},{vec3i2.Y},{vec3i2.Z}\"> ({Lang.Get("claimsobserver-teleport")}) </a>");
				ILogger logger = capi.Logger;
				InlineArray5<object> buffer2 = default(InlineArray5<object>);
				buffer2[0] = text;
				buffer2[1] = item.Description;
				buffer2[2] = vec3i2.X;
				buffer2[3] = vec3i2.Y;
				buffer2[4] = vec3i2.Z;
				logger.Event(string.Format("{0} Claim [{1}] at: ({2} {3} {4})", (ReadOnlySpan<object?>)buffer2));
			}
		}
		if (!flag)
		{
			capi.TriggerChatMessage(Lang.Get("claimsobserver-findclaims-none", Escape(text)));
		}
		return TextCommandResult.Success();
	}

	/// <summary>
	/// .claimaccess [name] — claims of other owners where the player is in the access list.
	/// Without a name, or with your own name, claims that give access to one of your groups are included too.
	/// Other players' group membership is not sent to the client, so for them only direct entries are shown.
	/// </summary>
	private TextCommandResult OnClaimAccess(TextCommandCallingArgs args)
	{
		List<LandClaim> all = capi.World.Claims?.All?.Where((LandClaim c) => c != null).ToList() ?? new List<LandClaim>();
		RefreshNames();
		IPlayer me = capi.World.Player;
		string query = (args.Parsers[0].GetValue() as string)?.Trim();
		bool self = string.IsNullOrEmpty(query) || string.Equals(query, me.PlayerName, StringComparison.OrdinalIgnoreCase) || query == me.PlayerUID;
		HashSet<string> uids = self ? new HashSet<string> { me.PlayerUID } : FindPlayerUids(query, all);
		string shownName = self ? me.PlayerName : (uids.Select((string u) => PlayerName(u, null)).FirstOrDefault((string n) => n != null && !uids.Contains(n)) ?? query);
		Dictionary<int, PlayerGroupMembership> myGroups = new Dictionary<int, PlayerGroupMembership>();
		if (self)
		{
			foreach (PlayerGroupMembership g in me.GetGroups() ?? Array.Empty<PlayerGroupMembership>())
			{
				myGroups[g.GroupUid] = g;
			}
		}
		Vec3i spawn = new Vec3i(capi.World.DefaultSpawnPosition.AsBlockPos.X, 0, capi.World.DefaultSpawnPosition.AsBlockPos.Z);
		List<string> lines = new List<string>();
		foreach (LandClaim claim in all)
		{
			if (claim.OwnedByPlayerUid != null && uids.Contains(claim.OwnedByPlayerUid))
			{
				continue;
			}
			EnumBlockAccessFlags flags = EnumBlockAccessFlags.None;
			List<string> via = new List<string>();
			if (claim.PermittedPlayerUids != null)
			{
				foreach (string uid in uids)
				{
					if (claim.PermittedPlayerUids.TryGetValue(uid, out var f) && f != EnumBlockAccessFlags.None)
					{
						flags |= f;
					}
				}
			}
			if (claim.PermittedPlayerGroupIds != null)
			{
				foreach (KeyValuePair<int, EnumBlockAccessFlags> g in claim.PermittedPlayerGroupIds)
				{
					if (g.Value != EnumBlockAccessFlags.None && myGroups.TryGetValue(g.Key, out var membership))
					{
						flags |= g.Value;
						via.Add(Lang.Get("claimsobserver-claimaccess-via-group", membership.GroupName));
					}
				}
			}
			if (flags == EnumBlockAccessFlags.None)
			{
				continue;
			}
			BlockPos c = claim.Center;
			Vec3i rel = c.ToVec3i() - spawn;
			string owner = Escape(claim.LastKnownOwnerName ?? "?");
			string desc = string.IsNullOrWhiteSpace(claim.Description) ? "" : " " + Escape(claim.Description);
			string viaText = via.Count > 0 ? " (" + string.Join(", ", via) + ")" : "";
			lines.Add($"[{owner}]{desc} — {ClaimsMapLayer.FormatAccessFlags(flags)}{viaText} <a href=\"claimsobserver://goto:{c.X},{c.Y},{c.Z}\">({rel.X} {rel.Y} {rel.Z})</a> <a href=\"claimsobserver://tpto:{rel.X},{rel.Y},{rel.Z}\">({Lang.Get("claimsobserver-teleport")})</a>");
		}
		if (lines.Count == 0)
		{
			capi.TriggerChatMessage(Lang.Get("claimsobserver-claimaccess-none", Escape(shownName)));
		}
		else
		{
			capi.TriggerChatMessage(Lang.Get("claimsobserver-claimaccess-header", Escape(shownName), lines.Count));
			foreach (string line in lines)
			{
				capi.TriggerChatMessage(line);
			}
		}
		return TextCommandResult.Success();
	}

	/// <summary>UIDs whose known name (or the UID itself) matches the query, case-insensitively.</summary>
	private HashSet<string> FindPlayerUids(string query, List<LandClaim> all)
	{
		HashSet<string> result = new HashSet<string>();
		bool Match(string name) => name != null && string.Equals(name.Trim(), query, StringComparison.OrdinalIgnoreCase);
		foreach (LandClaim claim in all)
		{
			if (claim.PermittedPlayerLastKnownPlayerName != null)
			{
				foreach (KeyValuePair<string, string> kv in claim.PermittedPlayerLastKnownPlayerName)
				{
					if (Match(kv.Value))
					{
						result.Add(kv.Key);
					}
				}
			}
			if (claim.PermittedPlayerUids != null && claim.PermittedPlayerUids.ContainsKey(query))
			{
				result.Add(query);
			}
		}
		foreach (KeyValuePair<string, string> kv in liveNames.Concat(navigatorNames))
		{
			if (Match(kv.Value))
			{
				result.Add(kv.Key);
			}
		}
		foreach (IPlayer p in capi.World.AllOnlinePlayers ?? Array.Empty<IPlayer>())
		{
			if (p != null && Match(p.PlayerName))
			{
				result.Add(p.PlayerUID);
			}
		}
		return result;
	}

	private static string Escape(string s)
	{
		return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
	}

	private TextCommandResult OnAccessModeClaims(TextCommandCallingArgs args)
	{
		General.AccessMode = !General.AccessMode;
		string message = Lang.Get(General.AccessMode ? "claimsobserver-accessmode-on" : "claimsobserver-accessmode-off");
		capi.TriggerChatMessage(message);
		return TextCommandResult.Success();
	}

	private bool OnOffClaimRadar(KeyCombination keyCombination)
	{
		if (!show)
		{
			show = true;
			timerForUpdateClaimRadar = capi.World.RegisterGameTickListener(UpdateClaimRadar, 1000);
			GenerateListShowClaim();
			AddClaimsToHighlight();
		}
		else
		{
			show = false;
			capi.World.UnregisterGameTickListener(timerForUpdateClaimRadar);
			ClearHighlightBlocks();
		}
		return true;
	}

	private void ClearHighlightBlocks()
	{
		for (int i = 0; i < countShowClaim; i++)
		{
			capi.World.HighlightBlocks(capi.World.Player, i + 100, new List<BlockPos>(), EnumHighlightBlocksMode.Absolute, EnumHighlightShape.Cube);
		}
	}

	private void UpdateClaimRadar(float dt)
	{
		GenerateListShowClaim();
		ClearHighlightBlocks();
		AddClaimsToHighlight();
	}

	private void GenerateListShowClaim()
	{
		claims.Clear();
		foreach (LandClaim item in capi.World.Claims.All.ToList())
		{
			foreach (Cuboidi area in item.Areas)
			{
				if (DistanceXZTo(capi.World.Player.Entity.SidedPos, area.Center.ToBlockPos()) < (double)ClientSettings.ViewDistance || DistanceXZTo(capi.World.Player.Entity.SidedPos, area.Start.ToBlockPos()) < (double)ClientSettings.ViewDistance || DistanceXZTo(capi.World.Player.Entity.SidedPos, area.End.ToBlockPos()) < (double)ClientSettings.ViewDistance)
				{
					claims.Add(item);
					break;
				}
			}
		}
	}

	private double DistanceXZTo(EntityPos player, BlockPos cube)
	{
		return Math.Sqrt(Math.Pow(player.X - (double)cube.X, 2.0) + Math.Pow(player.Z - (double)cube.Z, 2.0));
	}

	private void AddClaimsToHighlight()
	{
		int num = 0;
		List<BlockPos> list = new List<BlockPos>();
		foreach (LandClaim claim in claims)
		{
			List<int> colors;
			if (Config.ShowOwnClaimHighlighted && claim.OwnedByPlayerUid == capi.World.Player.PlayerUID)
			{
				if (!TryParseHexColor(Config.OwnClaimColor, out _ownClaimR, out _ownClaimG, out _ownClaimB))
				{
					_ownClaimR = 0.8f;
					_ownClaimG = 0.8f;
					_ownClaimB = 0.8f;
				}
				colors = new List<int> { ColorUtil.ToRgba(150, (int)(_ownClaimB * 255f), (int)(_ownClaimG * 255f), (int)(_ownClaimR * 255f)) };
			}
			else if (!General.AccessMode)
			{
				colors = new List<int> { OwnerNameToColor(claim.LastKnownOwnerName) };
			}
			else
			{
				float r;
				float g;
				float b;
				if (claim.TestPlayerAccess(capi.World.Player, EnumBlockAccessFlags.BuildOrBreak) != EnumPlayerAccessResult.Denied)
				{
					TryParseHexColor(General.AllCol, out r, out g, out b);
				}
				else if (claim.AllowUseEveryone)
				{
					TryParseHexColor(General.EveryUseCol, out r, out g, out b);
				}
				else if (claim.TestPlayerAccess(capi.World.Player, EnumBlockAccessFlags.Use) != EnumPlayerAccessResult.Denied)
				{
					TryParseHexColor(General.UseCol, out r, out g, out b);
				}
				else if (claim.TestPlayerAccess(capi.World.Player, EnumBlockAccessFlags.Traverse) != EnumPlayerAccessResult.Denied)
				{
					TryParseHexColor(General.TravCol, out r, out g, out b);
				}
				else
				{
					TryParseHexColor(General.NoneCol, out r, out g, out b);
				}
				colors = new List<int> { ColorUtil.ToRgba(150, (int)(b * 255f), (int)(g * 255f), (int)(r * 255f)) };
			}
			foreach (Cuboidi area in claim.Areas)
			{
				list.Clear();
				list.Add(new BlockPos(area.MinX, area.MinY, area.MinZ));
				list.Add(new BlockPos(area.MaxX, area.MaxY, area.MaxZ));
				capi.World.HighlightBlocks(capi.World.Player, num + 100, list, colors, EnumHighlightBlocksMode.Absolute, EnumHighlightShape.Cube);
				num++;
			}
		}
		countShowClaim = num;
	}

	public static int OwnerNameToColor(string input)
	{
		uint num = 2166136261u;
		uint num2 = 2166136261u;
		for (int i = 0; i < input.Length; i++)
		{
			byte b = (byte)input[i];
			num *= 328514948;
			num ^= b;
			num2 *= 221669321;
			num2 ^= b;
		}
		float h = (float)(num % 360) / 360f;
		float s = 0.8f + (float)(num2 % 51) / 255f;
		float v = 0.9f + (float)(num2 % 26) / 255f;
		var (num3, num4, num5) = HsvToRgb(h, s, v);
		return ColorUtil.ToRgba(150, (int)(num3 * 255f), (int)(num4 * 255f), (int)(num5 * 255f));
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

	private bool TryParseHexColor(string? hex, out float r, out float g, out float b)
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
}
