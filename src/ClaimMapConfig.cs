public class ClaimMapConfig
{
	public bool Disabled { get; set; }

	public bool DefaultState { get; set; }

	public bool ShowOwnClaimHighlighted { get; set; } = true;

	public bool ShowOnlyOwnClaims { get; set; }

	public bool ShowOnMinimap { get; set; } = true;

	public bool ShowCoordinates { get; set; } = true;

	public bool ShowClaimDescription { get; set; } = true;

	public bool ShowPermissions { get; set; } = true;

	public string OwnClaimColor { get; set; } = "#10FF10";

	public float FillAlpha { get; set; } = 0.15f;

	public float BorderAlpha { get; set; } = 0.9f;
}
