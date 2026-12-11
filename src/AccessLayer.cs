using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

public class AccessLayer : MapLayer
{
	private ICoreClientAPI capi;

	private bool IsOpened = false;

	public override string Title => "Access Claims";

	public override string LayerGroupCode => "accessclaims";

	public override EnumMapAppSide DataSide => EnumMapAppSide.Client;

	public override bool RequireChunkLoaded => false;

	public AccessLayer(ICoreAPI api, IWorldMapManager mapSink)
		: base(api, mapSink)
	{
		capi = (ICoreClientAPI)api;
		base.Active = General.AccessMode;
		IsOpened = General.AccessMode;
	}

	public override void OnTick(float dt)
	{
		if (IsOpened != base.Active)
		{
			General.AccessMode = base.Active;
			IsOpened = base.Active;
		}
		base.OnTick(dt);
	}
}
