using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;

/// <summary>
/// Claim lookups behind the chat commands. Runs on a background thread, so it touches only its arguments:
/// the caller passes a snapshot of the claim list. The client never edits a received claim, it only adds or replaces whole ones.
/// </summary>
internal static class ClaimSearch
{
	private const string OwnerPrefix = "Player ";

	internal sealed class Access
	{
		public LandClaim Claim;

		public EnumBlockAccessFlags Flags;

		/// <summary>Names of the groups that give the access, null if there are none.</summary>
		public List<string> Groups;
	}

	public static List<LandClaim> OwnedBy(LandClaim[] claims, string ownerName)
	{
		return Select(claims, (LandClaim claim) => claim.LastKnownOwnerName == ownerName ? claim : null);
	}

	/// <summary>Claims of other owners that are open to one of the players or to one of the groups, in the original order.</summary>
	public static List<Access> WithAccess(LandClaim[] claims, ICollection<string> uids, Dictionary<int, string> groups)
	{
		return Select(claims, (LandClaim claim) => Test(claim, uids, groups));
	}

	private static Access Test(LandClaim claim, ICollection<string> uids, Dictionary<int, string> groups)
	{
		if (claim.OwnedByPlayerUid != null && uids.Contains(claim.OwnedByPlayerUid))
		{
			return null;
		}
		EnumBlockAccessFlags flags = EnumBlockAccessFlags.None;
		List<string> via = null;
		if (claim.PermittedPlayerUids != null && claim.PermittedPlayerUids.Count > 0)
		{
			foreach (string uid in uids)
			{
				if (claim.PermittedPlayerUids.TryGetValue(uid, out var f))
				{
					flags |= f;
				}
			}
		}
		if (groups.Count > 0 && claim.PermittedPlayerGroupIds != null)
		{
			foreach (KeyValuePair<int, EnumBlockAccessFlags> g in claim.PermittedPlayerGroupIds)
			{
				if (g.Value != EnumBlockAccessFlags.None && groups.TryGetValue(g.Key, out var name))
				{
					flags |= g.Value;
					(via ??= new List<string>()).Add(name);
				}
			}
		}
		return flags == EnumBlockAccessFlags.None ? null : new Access { Claim = claim, Flags = flags, Groups = via };
	}

	/// <summary>
	/// UID → name of everyone whose known name, or UID, matches the query. Names are compared case-insensitively.
	/// </summary>
	public static Dictionary<string, string> FindPlayers(string query, LandClaim[] claims, IEnumerable<KeyValuePair<string, string>> otherNames)
	{
		Dictionary<string, string> result = new Dictionary<string, string>();
		void Check(string uid, string name)
		{
			if (uid == null)
			{
				return;
			}
			bool named = !string.IsNullOrWhiteSpace(name) && name != uid;
			if (uid == query || (named && string.Equals(name.Trim(), query, StringComparison.OrdinalIgnoreCase)))
			{
				if (named)
				{
					result[uid] = name.Trim();
				}
				else
				{
					result.TryAdd(uid, query);
				}
			}
		}
		foreach (KeyValuePair<string, string> kv in otherNames)
		{
			Check(kv.Key, kv.Value);
		}
		foreach (LandClaim claim in claims)
		{
			if (claim == null)
			{
				continue;
			}
			if (claim.PermittedPlayerLastKnownPlayerName != null)
			{
				foreach (KeyValuePair<string, string> kv in claim.PermittedPlayerLastKnownPlayerName)
				{
					Check(kv.Key, kv.Value);
				}
			}
			if (claim.PermittedPlayerUids != null && claim.PermittedPlayerUids.ContainsKey(query))
			{
				Check(query, null);
			}
			if (claim.LastKnownOwnerName != null && claim.LastKnownOwnerName.StartsWith(OwnerPrefix, StringComparison.Ordinal))
			{
				Check(claim.OwnedByPlayerUid, claim.LastKnownOwnerName.Substring(OwnerPrefix.Length));
			}
		}
		return result;
	}

	private static List<T> Select<T>(LandClaim[] claims, System.Func<LandClaim, T> pick) where T : class
	{
		return claims.Select((LandClaim claim) => claim == null ? null : pick(claim)).Where((T r) => r != null).ToList();
	}
}
