using System.Numerics;
using Vortice.Direct3D11;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Graphics
{
    public sealed class RenderPipeline<TConstants> : IDisposable where TConstants : unmanaged
    {
        private readonly DisposeCollector disposer = new();
        private readonly ID3D11Device device;
        private readonly ID3D11InputLayout inputLayout;
        private readonly ID3D11Buffer constantBuffer;
        private readonly ID3D11Buffer instanceBuffer;
        private readonly RenderStates states;

        private bool? instancing;

        private ID3D11Buffer? extraBuffer;
        private Type? extraType;

        public IMesh? Mesh { get; }

        public IMaterial Material { get; }

        public RenderPipeline(ID3D11Device device, IMesh mesh, IMaterial material, RenderStates? states = null)
            : this(device, mesh.InputElements, material, states)
        {
            Mesh = mesh;
            disposer.Collect(mesh);
        }

        public RenderPipeline(ID3D11Device device, InputElementDescription[] inputElements, IMaterial material, RenderStates? states = null)
        {
            Material = material;
            disposer.Collect(material);
            this.device = device;
            this.states = states ?? RenderStates.For(device);

            inputLayout = device.CreateInputLayout(inputElements, material.VertexShaderBytecode);
            disposer.Collect(inputLayout);
            constantBuffer = D3D11Buffers.CreateConstantBuffer<TConstants>(device);
            disposer.Collect(constantBuffer);
            instanceBuffer = D3D11Buffers.CreateConstantBuffer<Vector4>(device);
            disposer.Collect(instanceBuffer);
        }

        public void Draw<TExtra>(ID3D11DeviceContext context, in TConstants constants, in TExtra extra, in DrawSettings settings, IMesh? mesh = null)
            where TExtra : unmanaged
        {
            if (extraBuffer is null || extraType != typeof(TExtra))
            {
                disposer.RemoveAndDispose(ref extraBuffer);

                extraBuffer = D3D11Buffers.CreateConstantBuffer<TExtra>(device);
                disposer.Collect(extraBuffer);
                extraType = typeof(TExtra);
            }

            context.UpdateSubresource(in extra, extraBuffer);
            context.VSSetConstantBuffer(ShaderSlots.OwnConstants, extraBuffer);
            context.PSSetConstantBuffer(ShaderSlots.OwnConstants, extraBuffer);

            Draw(context, constants, settings, mesh);
        }

        public void Draw(ID3D11DeviceContext context, in TConstants constants, in DrawSettings settings, IMesh? mesh = null)
        {
            mesh ??= Mesh ?? throw new InvalidOperationException("形状を持たないパイプラインです。描画する形状を渡してください。");

            var copies = settings.Instances is null ? 0 : settings.InstanceCount;

            context.UpdateSubresource(in constants, constantBuffer);
            UseInstances(context, copies > 0);

            context.OMSetBlendState(settings.DepthOnly ? states.NoColorWrite : states.GetBlend(settings.Blend));

            context.OMSetDepthStencilState(DepthStateFor(settings));

            context.RSSetState(states.Rasterizer(settings.Culling));

            context.VSSetShader(Material.VertexShader);
            context.PSSetShader(settings.DepthOnly ? Material.DepthShader : Material.PixelShader);
            context.VSSetConstantBuffer(ShaderSlots.SceneConstants, constantBuffer);
            context.PSSetConstantBuffer(ShaderSlots.SceneConstants, constantBuffer);

            context.IASetInputLayout(inputLayout);
            context.IASetVertexBuffer(0, mesh.VertexBuffer, mesh.VertexStride, 0);
            context.IASetPrimitiveTopology(mesh.Topology);

            if (settings.Texture is not null)
            {
                context.PSSetShaderResource(ShaderSlots.Texture, settings.Texture);
                context.PSSetSampler(ShaderSlots.TextureSampler, settings.Sampler ?? states.LinearSampler);
            }

            BindSurface(context, settings);

            if (settings.Bones is not null)
                context.VSSetShaderResource(ShaderSlots.Bones, settings.Bones);

            if (settings.Morphs is not null)
                context.VSSetShaderResource(ShaderSlots.Morphs, settings.Morphs);

            if (copies > 0)
                context.VSSetShaderResource(ShaderSlots.Instances, settings.Instances!);

            if (mesh.IndexBuffer is not null)
            {
                context.IASetIndexBuffer(mesh.IndexBuffer, mesh.IndexFormat, 0);

                if (copies > 0)
                    context.DrawIndexedInstanced(mesh.DrawCount, copies, 0, 0, 0);
                else
                    context.DrawIndexed(mesh.DrawCount, 0, 0);
            }
            else if (copies > 0)
            {
                context.DrawInstanced(mesh.DrawCount, copies, 0, 0);
            }
            else
            {
                context.Draw(mesh.DrawCount, 0);
            }

            if (copies > 0)
                context.VSSetShaderResource(ShaderSlots.Instances, null!);

            ResetState(context, settings);
        }

        private void UseInstances(ID3D11DeviceContext context, bool used)
        {
            if (instancing != used)
            {
                var flag = new Vector4(used ? 1f : 0f, 0f, 0f, 0f);

                context.UpdateSubresource(in flag, instanceBuffer);
                instancing = used;
            }

            context.VSSetConstantBuffer(ShaderSlots.InstanceConstants, instanceBuffer);
        }

        private ID3D11DepthStencilState DepthStateFor(in DrawSettings settings)
        {
            if (settings.DepthOnly)
                return states.DepthDefault;

            if (settings.IgnoreDepth)
                return states.DepthDisabled;

            if (settings.MatchesDepth)
                return states.DepthEqual;

            return settings.SkipDepthWrite ? states.DepthTestOnly : states.DepthDefault;
        }

        private void BindSurface(ID3D11DeviceContext context, in DrawSettings settings)
        {
            if (settings.Bump is not null)
                context.PSSetShaderResource(ShaderSlots.Bump, settings.Bump);

            if (settings.Glow is not null)
                context.PSSetShaderResource(ShaderSlots.Glow, settings.Glow);

            if (settings.Feel is not null)
                context.PSSetShaderResource(ShaderSlots.Feel, settings.Feel);

            if (settings.Shade is not null)
                context.PSSetShaderResource(ShaderSlots.Shade, settings.Shade);

            if (settings.Mirror is not null)
                context.PSSetShaderResource(ShaderSlots.Mirror, settings.Mirror);

            if (settings.Sphere is not null)
            {
                context.PSSetShaderResource(ShaderSlots.Sphere, settings.Sphere);
                context.PSSetSampler(ShaderSlots.SphereSampler, states.LinearSampler);
            }
        }

        private static void ResetState(ID3D11DeviceContext context, in DrawSettings settings)
        {
            if (settings.Texture is not null)
                context.PSSetShaderResource(ShaderSlots.Texture, null!);

            if (settings.Bump is not null)
                context.PSSetShaderResource(ShaderSlots.Bump, null!);

            if (settings.Glow is not null)
                context.PSSetShaderResource(ShaderSlots.Glow, null!);

            if (settings.Feel is not null)
                context.PSSetShaderResource(ShaderSlots.Feel, null!);

            if (settings.Shade is not null)
                context.PSSetShaderResource(ShaderSlots.Shade, null!);

            if (settings.Mirror is not null)
                context.PSSetShaderResource(ShaderSlots.Mirror, null!);

            if (settings.Sphere is not null)
                context.PSSetShaderResource(ShaderSlots.Sphere, null!);

            if (settings.Bones is not null)
                context.VSSetShaderResource(ShaderSlots.Bones, null!);

            if (settings.Morphs is not null)
                context.VSSetShaderResource(ShaderSlots.Morphs, null!);

            context.OMSetBlendState(null);
            context.OMSetDepthStencilState(null);
            context.RSSetState(null);
        }

        public void Dispose()
        {
            disposer.Dispose();
        }
    }
}
