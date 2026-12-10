using ProtoBuf;

[ProtoContract]
public class ClaimMapConfigPacket
{
	[ProtoMember(1)]
	public bool DefaultState { get; set; }

	[ProtoMember(2)]
	public bool ShowOwnClaimHighlighted { get; set; }

	[ProtoMember(3)]
	public float FillAlpha { get; set; }

	[ProtoMember(4)]
	public float BorderAlpha { get; set; }

	[ProtoMember(5)]
	public string OwnClaimColor { get; set; } = "#10FF10";

	[ProtoMember(6)]
	public bool Disabled { get; set; }

	[ProtoMember(7)]
	public bool ShowOnlyOwnClaims { get; set; }

	[ProtoMember(8)]
	public bool ShowOnMinimap { get; set; }

	[ProtoMember(9)]
	public bool ShowCoordinates { get; set; }

	[ProtoMember(10)]
	public bool ShowClaimDescription { get; set; }

	[ProtoMember(11)]
	public bool ShowPermissions { get; set; }
}
