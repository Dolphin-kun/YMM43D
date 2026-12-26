using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using YMM43D.Player;
using YMM43D.Graphics;
using YMM43D.Graphics.Models;
using YMM43D.Commons;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace YMM43D.Plugin
{
    public abstract class VideoEffect3DProcessorBase(VideoEffect3DBase? owner, IGraphicsDevicesAndContext devices)
        : IVideoEffectProcessor, I3DVideoEffect, I3DSizeProvider, I3DLocalTransform, I3DBounds, I3DPlacedInstance, I3DAlive, I3DArrival
    {
        private const string SolidKey = "YMM43D.Solid";

        private readonly D2DTextureBridge textureBridge = new();
        private readonly Output3DRenderer renderer = new();

        private Vector2 inputSize;
        private Vector2 inputOffset;
        private Matrix4x4? localMatrix;
        private Matrix4x4? placement;
        private DeviceLease? lease;
        private ID3D11ShaderResourceView? bakedTexture;
        private nint bakedDeviceKey;
        private bool isDisposed;

        protected IGraphicsDevicesAndContext Devices { get; } = devices;

        public bool IsAlive => !isDisposed;

        protected virtual bool KeepsGroupMemberSolid => false;

        protected virtual bool ParentsGroupMembers => false;

        protected virtual bool PlacesGroupMember => false;

        protected internal virtual Vector3 GetPivot(in FrameContext time)
        {
            if (GroupMemberProcessor is not { } source)
                return Vector3.Zero;

            return PlacesGroupMember ? Vector3.Transform(source.GetPivot(time), GetSolidMatrix(source)) : source.GetPivot(time);
        }

        protected virtual Matrix4x4 GetGroupParentMatrix(in FrameContext time) => Matrix4x4.Identity;

        private GroupMember member = GroupMember.None;

        protected bool IsGroupEffect => member.IsGroup;

        protected bool IsChainedEffect => member.IsChained;

        protected bool IsOwnSolid => member.IsOwn;

        protected virtual bool AcceptsOwnSolid(I3DProvider solid, in FrameContext itemTime) => false;

        protected I3DProvider? GroupMemberSolid => member.Solid;

        protected VideoEffect3DProcessorBase? GroupMemberProcessor => member.Solid as VideoEffect3DProcessorBase;

        internal IGraphicsDevicesAndContext SourceDevices => Devices;

        protected ID2D1Image? Input { get; private set; }

        public EffectDescription? EffectDescription { get; private set; }

        internal int PlacedFrame { get; private set; } = -1;

        bool I3DArrival.HasArrived => PlacedFrame >= 0;

        [AllowNull]
        public ID2D1Image Output { get => field ?? throw new InvalidOperationException("まだ画像が生成されていません。Update を先に呼んでください。"); private set; }

        public virtual bool RequiresMappedTexture => false;

        public virtual bool ScalesToInputSize => GroupMemberSolid is null;

        public abstract void Draw(in Render3DContext render, DrawContext3D item);

        protected abstract WorldBounds GetLocalBounds(in FrameContext itemTime);

        WorldBounds I3DBounds.GetLocalBounds(in FrameContext itemTime) => Bounds(itemTime);

        protected virtual bool UsesGroupMemberBounds => true;

        private WorldBounds Bounds(in FrameContext itemTime)
            => UsesGroupMemberBounds && GroupMemberSolid is I3DBounds bounded ? bounded.GetLocalBounds(itemTime) : GetLocalBounds(itemTime);

        public DrawDescription Update(EffectDescription effectDescription)
        {
            EffectDescription = effectDescription;

            if (owner is IFlatOnly { StaysFlat: true } && Input is { } flat)
            {
                Output = flat;
                return effectDescription.DrawDescription;
            }

            SceneMotion.Advance(effectDescription, Devices);
            owner?.ReportInput(this, effectDescription.Layer, effectDescription.InputIndex, effectDescription.InputCount);

            FindGroupMemberSolid(effectDescription);

            var usesInput = UsesInput(effectDescription);
            var repaints = usesInput ? SceneWaitlist.Repaints(Devices, effectDescription) : [];

            if (usesInput)
                BakeInput();
            OnUpdating(effectDescription);

            var itemTime = FrameContext.FromItem(effectDescription);

            Matrix4x4 world;

            if (TryInheritTransform(out var inheritedLocal, out var inheritedPlacement))
            {
                world = inheritedLocal;
                placement = inheritedPlacement;
            }
            else
            {
                world = ScalesToInputSize && TryGetSize(out var size, out var offset)
                    ? WorldScale.CreateSizeMatrix(size, offset + size / 2f)
                    : Matrix4x4.Identity;
                world = ItemPlacement.WithCamera(world, effectDescription.DrawDescription.Camera);

                placement = ItemPlacement.GetWorldMatrix(effectDescription.DrawDescription);
            }

            localMatrix = world;
            PlacedFrame = effectDescription.TimelinePosition.Frame;

            var bounds = Bounds(itemTime);
            var self = (I3DProvider?)owner ?? this;
            var rendered = renderer.Render(Devices, effectDescription, bounds, world, DrawOutput, out var imageReach, self: self, placement: placement, repaints: repaints, refresh: BakeInput);

            Output = Compose(rendered, effectDescription, (extra, draw, reach) => extra.Render(Devices, effectDescription, reach, world, draw, out _, self: self, placement: placement, setup: renderer.Setup, repaints: SceneWaitlist.Repaints(Devices, effectDescription)));

            SceneRevision.Advance();
            SceneWaitlist.Arrive(Devices, effectDescription);

            return Neutralize(effectDescription.DrawDescription, imageReach).SetCustomValue<I3DProvider>(this, SolidKey);
        }

        protected virtual void DrawOutput(in Render3DContext render, DrawContext3D item) => Draw(render, item);

        protected virtual ID2D1Image Compose(ID2D1Image rendered, EffectDescription effectDescription, Func<Output3DRenderer, Draw3DCallback, WorldBounds, ID2D1Image> renderAgain) => rendered;

        protected virtual void OnUpdating(EffectDescription effectDescription)
        {
        }

        protected virtual bool UsesInput(EffectDescription effectDescription)
            => !(IsOwnSolid && GroupMemberSolid is { } solid && owner is I3DIgnoresSourceImage ignoring && ignoring.IgnoresImageOf(solid));

        protected virtual bool TryInheritTransform(out Matrix4x4 local, out Matrix4x4 world)
        {
            local = Matrix4x4.Identity;
            world = Matrix4x4.Identity;

            if (EffectDescription is not { } description || (GroupMemberSolid is null && !(IsGroupEffect && ParentsGroupMembers)))
                return false;

            var parent = IsGroupEffect ? GetGroupParentMatrix(FrameContext.FromItem(description)) : Matrix4x4.Identity;

            if (GroupMemberProcessor is { } source && source.TryGetPlacement(out var placed))
            {
                local = PlacesGroupMember ? Matrix4x4.Identity : GetSolidMatrix(source);
                world = placed * parent;
                return true;
            }

            world = ItemPlacement.GetWorldMatrix(description.DrawDescription) * parent;
            return true;
        }

        protected static Matrix4x4 GetSolidMatrix(I3DProvider solid) => solid is I3DLocalTransform placed && placed.TryGetLocalMatrix(out var matrix) ? matrix : Matrix4x4.Identity;

        private void FindGroupMemberSolid(EffectDescription description) => member = LocateGroupMember(description);

        private GroupMember LocateGroupMember(EffectDescription description)
        {
            if (!KeepsGroupMemberSolid || owner is null || SceneDepthCollector.FindOwner(description) is not { } item)
                return GroupMember.None;

            if (GroupEffectSource.IsOnGroup(item, owner))
                return new GroupMember(GroupEffectSource.Find(item, description, owner, Devices, this), true, false, false);

            if (description.DrawDescription.TryGetCustomValue<I3DProvider>(out var chained, SolidKey) && chained is not null && !ReferenceEquals(chained, this))
                return new GroupMember(chained, false, true, false);

            if (GroupEffectSource.FindOwnSolid(item, Devices, this) is { } own
                && AcceptsOwnSolid(own, FrameContext.FromItem(description)))
            {
                return new GroupMember(own, false, false, true);
            }

            return GroupMember.None;
        }

        private sealed record GroupMember(I3DProvider? Solid, bool IsGroup, bool IsChained, bool IsOwn)
        {
            public static GroupMember None { get; } = new(null, false, false, false);
        }

        protected bool TryDrawGroupMemberSolid(in Render3DContext render, in DrawContext3D item)
        {
            if (GroupMemberSolid is not { } source)
                return false;

            source.Draw(render, item with { Texture = null });

            return true;
        }

        private static DrawDescription Neutralize(DrawDescription draw, float imageReach) => draw with
        {
            Draw = Vector3.Zero,
            CenterPoint = Vector2.Zero,
            Zoom = Vector2.One,
            Rotation = Vector3.Zero,
            Invert = false,
            Camera = Matrix4x4.Identity,
            PerspectiveDistance = ScreenPlacement.GetFlatPerspectiveDistance(draw.PerspectiveDistance, imageReach),
        };

        public void SetInput(ID2D1Image? input)
        {
            lock (D2DGate.Sync)
                Input = input;
        }

        public void ClearInput()
        {
            lock (D2DGate.Sync)
                Input = null;
        }

        private void BakeInput()
        {
            if (Input is not { } input)
                return;

            var device = (lease ??= GraphicsDevicePool.Acquire()).Device;

            var texture = textureBridge.GetTexture(device, Devices, input, this, out var bounds);

            inputSize = new Vector2(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
            inputOffset = new Vector2(bounds.Left, bounds.Top);

            bakedTexture = texture;
            bakedDeviceKey = texture is null ? nint.Zero : device.NativePointer;
            InputVersion++;
        }

        protected int InputVersion { get; private set; }

        protected ModelImage? ReadInput()
        {
            lock (D2DGate.Sync)
            {
                if (isDisposed || bakedTexture is null || lease is not { } held)
                    return null;

                lock (held.Device)
                {
                    using var resource = bakedTexture.Resource;
                    using var texture = resource.QueryInterface<ID3D11Texture2D>();
                    var description = texture.Description;

                    using var staging = held.Device.CreateTexture2D(description with
                    {
                        Usage = ResourceUsage.Staging,
                        BindFlags = BindFlags.None,
                        CPUAccessFlags = CpuAccessFlags.Read,
                        MiscFlags = ResourceOptionFlags.None,
                    });

                    held.Context.CopyResource(staging, texture);

                    var map = held.Context.Map(staging, 0, MapMode.Read);

                    try
                    {
                        var width = description.Width;
                        var height = description.Height;
                        var pixels = new byte[width * height * 4];

                        for (var y = 0; y < height; y++)
                            Marshal.Copy(map.DataPointer + y * (nint)map.RowPitch, pixels, y * width * 4, width * 4);

                        return new ModelImage(width, height, pixels);
                    }
                    finally
                    {
                        held.Context.Unmap(staging, 0);
                    }
                }
            }
        }

        public virtual ID3D11ShaderResourceView? GetTexture(ID3D11Device device)
        {
            if (GroupMemberSolid is { } solid)
                return (solid as I3DTextureProvider)?.GetTexture(device);

            lock (D2DGate.Sync)
            {
                if (isDisposed || bakedDeviceKey == nint.Zero)
                    return null;

                return bakedDeviceKey == device.NativePointer ? bakedTexture : null;
            }
        }

        public virtual bool HasTexture(ID3D11Device device)
            => GroupMemberSolid is { } solid
                ? solid is I3DTextureProvider textured && textured.HasTexture(device)
                : !Volatile.Read(ref isDisposed) && Volatile.Read(ref bakedDeviceKey) == device.NativePointer;

        public bool TryGetLocalMatrix(out Matrix4x4 matrix)
        {
            matrix = localMatrix ?? Matrix4x4.Identity;
            return localMatrix.HasValue;
        }

        public bool TryGetPlacement(out Matrix4x4 world)
        {
            world = placement ?? Matrix4x4.Identity;
            return placement.HasValue;
        }

        public virtual bool TryGetSize(out Vector2 size, out Vector2 offset)
        {
            size = inputSize;
            offset = inputOffset;
            return size.X > 0 && size.Y > 0;
        }

        public virtual void Dispose()
        {
            lock (D2DGate.Sync)
            {
                isDisposed = true;
                bakedTexture = null;
                bakedDeviceKey = nint.Zero;
                Input = null;
                Output = null;
            }

            owner?.DetachProcessor(this);
            renderer.Dispose();
            textureBridge.Dispose();

            lease?.Dispose();
            lease = null;

            GC.SuppressFinalize(this);
        }
    }
}
