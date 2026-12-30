using SharpDX.Direct3D11;
using SharpDX.DXGI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Device = SharpDX.Direct3D11.Device;
using Buffer = SharpDX.Direct3D11.Buffer;
using MapFlags = SharpDX.Direct3D11.MapFlags;
using SharpDX;
using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Rendering
{

    public struct BasicShaderVSSceneVars
    {
        public Matrix ViewProj;
        public Vector4 WindVector;
    }
    public struct BasicShaderVSEntityVars
    {
        public Vector4 CamRel;
        public Quaternion Orientation;
        public uint HasSkeleton;
        public uint HasTransforms;
        public uint TintPaletteIndex;
        public uint Pad1;
        public Vector3 Scale;
        public uint IsInstanced;
    }
    public struct BasicShaderVSModelVars
    {
        public Matrix Transform;
    }
    public struct BasicShaderVSGeomVars
    {
        public uint EnableTint;
        public float TintYVal;
        public uint IsDecal;
        public uint EnableWind;
        public Vector4 WindOverrideParams;
        public Vector4 globalAnimUV0;
        public Vector4 globalAnimUV1;
    }
    public struct BasicShaderPSSceneVars
    {
        public ShaderGlobalLightParams GlobalLights;
        public uint EnableShadows;
        public uint RenderMode;//0=default, 1=normals, 2=tangents, 3=colours, 4=texcoords, 5=diffuse, 6=normalmap, 7=spec, 8=direct
        public uint RenderModeIndex; //colour/texcoord index
        public uint RenderSamplerCoord; //which texcoord to use in single texture mode
    }
    public struct BasicShaderPSGeomVars
    {
        public uint EnableTexture;//1+=diffuse1, 2+=diffuse2
        public uint EnableTint;
        public uint EnableNormalMap;
        public uint EnableSpecMap;
        public uint EnableDetailMap;
        public uint IsDecal;
        public uint IsEmissive;
        public uint IsDistMap;
        public float bumpiness;
        public float AlphaScale;
        public float HardAlphaBlend;
        public float useTessellation;
        public Vector4 detailSettings;
        public Vector3 specMapIntMask;
        public float specularIntensityMult;
        public float specularFalloffMult;
        public float specularFresnel;
        public float wetnessMultiplier;
        public uint SpecOnly;
        public Vector4 TextureAlphaMask;
        public uint EnableEnvMap;//0=off, 1=2D GTA spherical, 2=TextureCube, 3=2D equirectangular pano
        public float ReflectivePower;
        public uint EnvMapMode;//0=standard, 1=glass, 2=mirror
        public float EnvMapGloss;//0=sharp mip0, 1=rough max mip
    }
    public struct BasicShaderInstGlobalMatrix
    {
        public Vector4 Row1;
        public Vector4 Row2;
        public Vector4 Row3;
    }
    public struct BasicShaderInstGlobals
    {
        public BasicShaderInstGlobalMatrix M0;
        public BasicShaderInstGlobalMatrix M1;
        public BasicShaderInstGlobalMatrix M2;
        public BasicShaderInstGlobalMatrix M3;
        public BasicShaderInstGlobalMatrix M4;
        public BasicShaderInstGlobalMatrix M5;
        public BasicShaderInstGlobalMatrix M6;
        public BasicShaderInstGlobalMatrix M7;
    }
    public struct BasicShaderInstLocals
    {
        public Vector3 vecBatchAabbMin;
        public float instPad0;
        public Vector3 vecBatchAabbDelta;
        public float instPad1;
        public Vector4 vecPlayerPos;
        public Vector2 _vecCollParams;
        public Vector2 instPad2;
        public Vector4 fadeAlphaDistUmTimer;
        public Vector4 uMovementParams;
        public Vector4 _fakedGrassNormal;
        public Vector3 gScaleRange;
        public float instPad3;
        public Vector4 gWindBendingGlobals;
        public Vector2 gWindBendScaleVar;
        public float gAlphaTest;
        public float gAlphaToCoverageScale;
        public Vector3 gLodFadeInstRange;
        public uint gUseComputeShaderOutputBuffer;
    }

    public class BasicShader : Shader, IDisposable
    {
        bool disposed = false;

        VertexShader basicvspnct;
        VertexShader basicvspnctt;
        VertexShader basicvspncttt;
        VertexShader basicvspncct;
        VertexShader basicvspncctt;
        VertexShader basicvspnccttt;
        VertexShader basicvspnctx;
        VertexShader basicvspncctx;
        VertexShader basicvspncttx;
        VertexShader basicvspnccttx;
        VertexShader basicvspnctttx;
        VertexShader basicvspncctttx;
        VertexShader basicvspbbnct;
        VertexShader basicvspbbnctx;
        VertexShader basicvspbbnctt;
        VertexShader basicvspbbncttt;
        VertexShader basicvspbbncct;
        VertexShader basicvspbbncctx;
        VertexShader basicvspbbnccttx;
        VertexShader basicvspbbncttx;
        VertexShader basicvsbox;
        VertexShader basicvssphere;
        VertexShader basicvscapsule;
        VertexShader basicvscylinder;
        PixelShader basicps;
        PixelShader basicpsdef;
        GpuVarsBuffer<BasicShaderVSSceneVars> VSSceneVars;
        GpuVarsBuffer<BasicShaderVSEntityVars> VSEntityVars;
        GpuVarsBuffer<BasicShaderVSModelVars> VSModelVars;
        GpuVarsBuffer<BasicShaderVSGeomVars> VSGeomVars;
        GpuVarsBuffer<BasicShaderPSSceneVars> PSSceneVars;
        GpuVarsBuffer<BasicShaderPSGeomVars> PSGeomVars;
        GpuVarsBuffer<BasicShaderInstGlobals> InstGlobalVars;
        GpuVarsBuffer<BasicShaderInstLocals> InstLocalVars;
        GpuABuffer<Matrix3_s> BoneMatrices;
        GpuABuffer<Vector4> ClothVertices;
        SamplerState texsampler;
        SamplerState texsampleranis;
        SamplerState texsamplertnt;
        SamplerState texsamplertntyft;
        SamplerState envsampler;
        Device deviceRef;
        Texture2D defaultEnvCubeTex;
        ShaderResourceView defaultEnvCubeSRV;
        Vector3 lastEnvSunDir = new Vector3(0, 0, -999);
        Vector3 lastEnvZenith = Vector3.Zero;
        Vector3 lastEnvHorizon = Vector3.Zero;
        Vector3 lastEnvGround = Vector3.Zero;
        bool defaultEnvCubeInited = false;
        const int EnvCubeSize = 128;
        const int EnvCubeMips = 6;
        UnitCube cube; //for collision box render
        UnitSphere sphere; //for collision sphere render
        UnitCapsule capsule; //for collision capsule render
        UnitCylinder cylinder; //for collision cylinder render

        public bool AnisotropicFilter = false;
        public bool DecalMode = false;
        public float AlphaScale = 1.0f;
        public Vector4 WindVector = Vector4.Zero;
        public WorldRenderMode RenderMode = WorldRenderMode.Default;
        public int RenderVertexColourIndex = 1;
        public int RenderTextureCoordIndex = 1;
        public int RenderTextureSamplerCoord = 1;
        public ShaderParamNames RenderTextureSampler = ShaderParamNames.DiffuseSampler;
        public bool SpecularEnable = true;
        public bool Deferred = false;
        public bool ReflectionsEnable = true;
        public bool ForceGtaCubemap = false;

        Matrix3_s[] defaultBoneMatrices;
        bool defaultBoneMatricesBound = false;

        private Dictionary<VertexType, InputLayout> layouts = new Dictionary<VertexType, InputLayout>();

        public BasicShader(Device device)
        {
            deviceRef = device;
            byte[] vspnctbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCT.cso");
            byte[] vspncttbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCTT.cso");
            byte[] vspnctttbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCTTT.cso");
            byte[] vspncctbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCCT.cso");
            byte[] vspnccttbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCCTT.cso");
            byte[] vspncctttbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCCTTT.cso");
            byte[] vspnctxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCTX.cso");
            byte[] vspncctxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCCTX.cso");
            byte[] vspncttxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCTTX.cso");
            byte[] vspnccttxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCCTTX.cso");
            byte[] vspnctttxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCTTTX.cso");
            byte[] vspncctttxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PNCCTTTX.cso");

            byte[] vspbbnctbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCT.cso");
            byte[] vspbbnctxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCTX.cso");
            byte[] vspbbncttbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCTT.cso");
            byte[] vspbbnctttbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCTTT.cso");
            byte[] vspbbncctbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCCT.cso");
            byte[] vspbbncctxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCCTX.cso");
            byte[] vspbbnccttxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCCTTX.cso");
            byte[] vspbbncttxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_PBBNCTTX.cso");

            byte[] vsboxbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_Box.cso");
            byte[] vsspherebytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_Sphere.cso");
            byte[] vscapsulebytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_Capsule.cso");
            byte[] vscylinderbytes = PathUtil.ReadAllBytes("Shaders\\BasicVS_Cylinder.cso");
            byte[] psbytes = PathUtil.ReadAllBytes("Shaders\\BasicPS.cso");
            byte[] psdefbytes = PathUtil.ReadAllBytes("Shaders\\BasicPS_Deferred.cso");

            basicvspnct = new VertexShader(device, vspnctbytes);
            basicvspnctt = new VertexShader(device, vspncttbytes);
            basicvspncttt = new VertexShader(device, vspnctttbytes);
            basicvspncct = new VertexShader(device, vspncctbytes);
            basicvspncctt = new VertexShader(device, vspnccttbytes);
            basicvspnccttt = new VertexShader(device, vspncctttbytes);
            basicvspnctx = new VertexShader(device, vspnctxbytes);
            basicvspncctx = new VertexShader(device, vspncctxbytes);
            basicvspncttx = new VertexShader(device, vspncttxbytes);
            basicvspnccttx = new VertexShader(device, vspnccttxbytes);
            basicvspnctttx = new VertexShader(device, vspnctttxbytes);
            basicvspncctttx = new VertexShader(device, vspncctttxbytes);
            basicvspbbnct = new VertexShader(device, vspbbnctbytes);
            basicvspbbnctx = new VertexShader(device, vspbbnctxbytes);
            basicvspbbnctt = new VertexShader(device, vspbbncttbytes);
            basicvspbbncttt = new VertexShader(device, vspbbnctttbytes);
            basicvspbbncct = new VertexShader(device, vspbbncctbytes);
            basicvspbbncctx = new VertexShader(device, vspbbncctxbytes);
            basicvspbbnccttx = new VertexShader(device, vspbbnccttxbytes);
            basicvspbbncttx = new VertexShader(device, vspbbncttxbytes);
            basicvsbox = new VertexShader(device, vsboxbytes);
            basicvssphere = new VertexShader(device, vsspherebytes);
            basicvscapsule = new VertexShader(device, vscapsulebytes);
            basicvscylinder = new VertexShader(device, vscylinderbytes);
            basicps = new PixelShader(device, psbytes);
            basicpsdef = new PixelShader(device, psdefbytes);

            VSSceneVars = new GpuVarsBuffer<BasicShaderVSSceneVars>(device);
            VSEntityVars = new GpuVarsBuffer<BasicShaderVSEntityVars>(device);
            VSModelVars = new GpuVarsBuffer<BasicShaderVSModelVars>(device);
            VSGeomVars = new GpuVarsBuffer<BasicShaderVSGeomVars>(device);
            PSSceneVars = new GpuVarsBuffer<BasicShaderPSSceneVars>(device);
            PSGeomVars = new GpuVarsBuffer<BasicShaderPSGeomVars>(device);
            InstGlobalVars = new GpuVarsBuffer<BasicShaderInstGlobals>(device);
            InstLocalVars = new GpuVarsBuffer<BasicShaderInstLocals>(device);
            BoneMatrices = new GpuABuffer<Matrix3_s>(device, 255);
            ClothVertices = new GpuABuffer<Vector4>(device, 254);

            InitInstGlobalVars();


            //supported layouts - requires Position, Normal, Colour, Texcoord
            layouts.Add(VertexType.Default, new InputLayout(device, vspnctbytes, VertexTypeGTAV.GetLayout(VertexType.Default)));
            layouts.Add(VertexType.PNCH2, new InputLayout(device, vspnctbytes, VertexTypeGTAV.GetLayout(VertexType.PNCH2, VertexDeclarationTypes.GTAV3)));//TODO?
            layouts.Add(VertexType.PNCTT, new InputLayout(device, vspncttbytes, VertexTypeGTAV.GetLayout(VertexType.PNCTT)));
            layouts.Add(VertexType.PNCTTT, new InputLayout(device, vspnctttbytes, VertexTypeGTAV.GetLayout(VertexType.PNCTTT)));
            layouts.Add(VertexType.PNCCT, new InputLayout(device, vspncctbytes, VertexTypeGTAV.GetLayout(VertexType.PNCCT)));
            layouts.Add(VertexType.PNCCTT, new InputLayout(device, vspnccttbytes, VertexTypeGTAV.GetLayout(VertexType.PNCCTT)));
            layouts.Add(VertexType.PNCCTTTT, new InputLayout(device, vspncctttbytes, VertexTypeGTAV.GetLayout(VertexType.PNCCTTTT)));//TODO..?



            //normalmap layouts - requires Position, Normal, Colour, Texcoord, Tangent (X)
            layouts.Add(VertexType.DefaultEx, new InputLayout(device, vspnctxbytes, VertexTypeGTAV.GetLayout(VertexType.DefaultEx)));
            layouts.Add(VertexType.PCCH2H4, new InputLayout(device, vspnctxbytes, VertexTypeGTAV.GetLayout(VertexType.PCCH2H4, VertexDeclarationTypes.GTAV2)));
            layouts.Add(VertexType.PNCCTX, new InputLayout(device, vspncctxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCCTX)));
            layouts.Add(VertexType.PNCTTX, new InputLayout(device, vspncttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCTTX)));
            layouts.Add(VertexType.PNCCTTX, new InputLayout(device, vspnccttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCCTTX)));
            layouts.Add(VertexType.PNCCTTX_2, new InputLayout(device, vspnccttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCCTTX_2)));
            layouts.Add(VertexType.PNCTTTX, new InputLayout(device, vspnctttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCTTTX)));
            layouts.Add(VertexType.PNCTTTX_2, new InputLayout(device, vspnctttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCTTTX_2)));
            layouts.Add(VertexType.PNCTTTX_3, new InputLayout(device, vspnctttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCTTTX_3)));
            layouts.Add(VertexType.PNCTTTTX, new InputLayout(device, vspnctttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCTTTTX)));//TODO
            layouts.Add(VertexType.PNCCTTTX, new InputLayout(device, vspncctttxbytes, VertexTypeGTAV.GetLayout(VertexType.PNCCTTTX)));



            //skinned layouts
            layouts.Add(VertexType.PBBNCT, new InputLayout(device, vspbbnctbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCT)));
            layouts.Add(VertexType.PBBNCTX, new InputLayout(device, vspbbnctxbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCTX)));
            layouts.Add(VertexType.PBBNCTT, new InputLayout(device, vspbbncttbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCTT)));
            layouts.Add(VertexType.PBBNCTTT, new InputLayout(device, vspbbnctttbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCTTT)));
            layouts.Add(VertexType.PBBNCCT, new InputLayout(device, vspbbncctbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCCT)));
            layouts.Add(VertexType.PBBNCCTT, new InputLayout(device, vspbbncctbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCCTT)));//TODO
            layouts.Add(VertexType.PBBNCCTX, new InputLayout(device, vspbbncctxbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCCTX)));
            layouts.Add(VertexType.PBBNCTTX, new InputLayout(device, vspbbncttxbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCTTX)));
            layouts.Add(VertexType.PBBNCTTTX, new InputLayout(device, vspbbncttxbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCTTTX)));//TODO
            layouts.Add(VertexType.PBBNCCTTX, new InputLayout(device, vspbbnccttxbytes, VertexTypeGTAV.GetLayout(VertexType.PBBNCCTTX)));
            //PBBCCT todo
            //PBBNC todo




            texsampler = new SamplerState(device, new SamplerStateDescription()
            {
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                BorderColor = Color.Black,
                ComparisonFunction = Comparison.Always,
                Filter = Filter.MinMagMipLinear,
                MaximumAnisotropy = 1,
                MaximumLod = float.MaxValue,
                MinimumLod = 0,
                MipLodBias = 0,
            });
            texsampleranis = new SamplerState(device, new SamplerStateDescription()
            {
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                BorderColor = Color.Black,
                ComparisonFunction = Comparison.Always,
                Filter = Filter.Anisotropic,
                MaximumAnisotropy = 8,
                MaximumLod = float.MaxValue,
                MinimumLod = 0,
                MipLodBias = 0,
            });
            texsamplertnt = new SamplerState(device, new SamplerStateDescription()
            {
                AddressU = TextureAddressMode.Clamp,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                BorderColor = Color.White,
                ComparisonFunction = Comparison.Always,
                Filter = Filter.MinMagMipPoint,
                MaximumAnisotropy = 1,
                MaximumLod = float.MaxValue,
                MinimumLod = 0,
                MipLodBias = 0,
            });
            texsamplertntyft = new SamplerState(device, new SamplerStateDescription()
            {
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                BorderColor = Color.White,
                ComparisonFunction = Comparison.Always,
                Filter = Filter.MinMagMipPoint,
                MaximumAnisotropy = 1,
                MaximumLod = float.MaxValue,
                MinimumLod = 0,
                MipLodBias = 0,
            });
            envsampler = new SamplerState(device, new SamplerStateDescription()
            {
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Clamp,
                AddressW = TextureAddressMode.Clamp,
                BorderColor = Color.Black,
                ComparisonFunction = Comparison.Always,
                Filter = Filter.MinMagMipLinear,
                MaximumAnisotropy = 1,
                MaximumLod = float.MaxValue,
                MinimumLod = 0,
                MipLodBias = 0,
            });

            // Initialize default GTA V Los Santos style environment cubemap immediately (works even without GameFileCache)
            InitDefaultEnvCubemap(
                Vector3.Normalize(new Vector3(0.45f, -0.55f, 0.70f)),
                new Vector3(0.20f, 0.44f, 0.78f),
                new Vector3(0.76f, 0.84f, 0.92f),
                new Vector3(0.22f, 0.21f, 0.20f),
                new Vector3(1.0f, 0.95f, 0.85f));


            cube = new UnitCube(device, vsboxbytes, false, false, true);
            sphere = new UnitSphere(device, vsspherebytes, 4);
            capsule = new UnitCapsule(device, vscapsulebytes, 4);
            cylinder = new UnitCylinder(device, vscylinderbytes, 8);

            defaultBoneMatrices = new Matrix3_s[255];
            for (int i = 0; i < 255; i++)
            {
                defaultBoneMatrices[i].Row1 = Vector4.UnitX;
                defaultBoneMatrices[i].Row2 = Vector4.UnitY;
                defaultBoneMatrices[i].Row3 = Vector4.UnitZ;
            }
        }

        private static Vector3 GetCubeFaceDir(int face, float u, float v)
        {
            // Standard D3D11 cubemap basis (+Y is up). GTA world is Z-up, sampled via refl.xzy.
            Vector3 d;
            switch (face)
            {
                case 0: d = new Vector3(1.0f, -v, -u); break;  // +X
                case 1: d = new Vector3(-1.0f, -v, u); break;  // -X
                case 2: d = new Vector3(u, 1.0f, v); break;    // +Y (sky/zenith)
                case 3: d = new Vector3(u, -1.0f, -v); break;  // -Y (ground)
                case 4: d = new Vector3(u, -v, 1.0f); break;   // +Z
                default: d = new Vector3(-u, -v, -1.0f); break;// -Z
            }
            return Vector3.Normalize(d);
        }

        private static byte FloatToByte(float v)
        {
            if (v <= 0.0f) return 0;
            if (v >= 1.0f) return 255;
            return (byte)(v * 255.0f + 0.5f);
        }

        private static float Hash2D(float x, float y)
        {
            float s = (float)Math.Sin(x * 127.1 + y * 311.7) * 43758.5453f;
            return s - (float)Math.Floor(s);
        }

        private static float ValueNoise2D(float x, float y)
        {
            float ix = (float)Math.Floor(x);
            float iy = (float)Math.Floor(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3.0f - 2.0f * fx);
            float uy = fy * fy * (3.0f - 2.0f * fy);
            float a = Hash2D(ix, iy);
            float b = Hash2D(ix + 1.0f, iy);
            float c = Hash2D(ix, iy + 1.0f);
            float d = Hash2D(ix + 1.0f, iy + 1.0f);
            return a + (b - a) * ux + (c - a) * uy + (a - b - c + d) * ux * uy;
        }

        private static float FbmClouds(float x, float y)
        {
            float v = 0.0f;
            float amp = 0.5f;
            float freq = 1.0f;
            for (int i = 0; i < 4; i++)
            {
                v += amp * ValueNoise2D(x * freq, y * freq);
                freq *= 2.05f;
                amp *= 0.5f;
            }
            return v;
        }

        private static byte[][] BuildEnvCubemapData(Vector3 sunDirWorld, Vector3 zenithCol, Vector3 horizonCol, Vector3 groundCol, Vector3 sunCol)
        {
            // Map GTA Z-up sunDir to D3D cubemap Y-up space via .xzy
            Vector3 sunDirCube = Vector3.Normalize(new Vector3(sunDirWorld.X, sunDirWorld.Z, sunDirWorld.Y));
            float sunElev = Math.Max(0.0f, sunDirCube.Y);
            float dayFactor = Math.Max(0.08f, Math.Min(1.0f, (sunDirCube.Y + 0.15f) / 0.65f));
            Vector3 cloudCol = Vector3.Lerp(new Vector3(0.45f, 0.42f, 0.48f), new Vector3(0.96f, 0.96f, 0.94f), dayFactor);
            Vector3 skylineCol = Vector3.Lerp(groundCol * 0.65f, horizonCol * 0.48f, 0.45f);
            Vector3 windowGlowCol = new Vector3(0.95f, 0.85f, 0.65f) * (dayFactor < 0.35f ? 0.55f : 0.0f);

            int subCount = 6 * EnvCubeMips;
            byte[][] subresources = new byte[subCount][];

            for (int face = 0; face < 6; face++)
            {
                int w = EnvCubeSize;
                int h = EnvCubeSize;
                byte[] mip0 = new byte[w * h * 4];

                for (int y = 0; y < h; y++)
                {
                    float v = ((y + 0.5f) / h) * 2.0f - 1.0f;
                    for (int x = 0; x < w; x++)
                    {
                        float u = ((x + 0.5f) / w) * 2.0f - 1.0f;
                        Vector3 d = GetCubeFaceDir(face, u, v);
                        Vector3 col;

                        if (d.Y >= 0.0f)
                        {
                            // Upper hemisphere: horizon -> zenith gradient
                            float t = (float)Math.Pow(Math.Min(1.0f, d.Y), 0.55);
                            col = Vector3.Lerp(horizonCol, zenithCol, t);

                            // Subtle procedural Los Santos scattered clouds
                            if (d.Y > 0.04f)
                            {
                                float invY = 1.0f / (d.Y + 0.25f);
                                float cNoise = FbmClouds(d.X * invY * 1.6f + 3.1f, d.Z * invY * 1.6f - 1.7f);
                                float cMask = Math.Max(0.0f, Math.Min(1.0f, (cNoise - 0.50f) * 3.8f));
                                cMask *= Math.Min(1.0f, (d.Y - 0.04f) * 4.5f) * Math.Min(1.0f, (1.0f - d.Y * 0.35f));
                                col = Vector3.Lerp(col, cloudCol, cMask * 0.55f);
                            }

                            // Subtle distant Los Santos skyline silhouette along the horizon
                            float az = (float)Math.Atan2(d.Z, d.X);
                            float bldg = (float)(Math.Sin(az * 7.0) * 0.3 + Math.Sin(az * 19.0 + 1.2) * 0.25 + Math.Sin(az * 37.0 + 2.7) * 0.2);
                            float cityHeight = Math.Max(0.0f, 0.03f + 0.06f * (bldg * 0.5f + 0.5f));
                            // Slightly taller downtown cluster in one direction
                            float downtown = Math.Max(0.0f, (float)Math.Cos(az - 0.8));
                            cityHeight += (float)Math.Pow(downtown, 4.0) * 0.09f * (0.6f + 0.4f * (float)Math.Sin(az * 43.0));
                            if (d.Y < cityHeight)
                            {
                                float shade = 0.85f + 0.15f * (float)Math.Sin(az * 51.0);
                                col = skylineCol * shade;
                                if (windowGlowCol.X > 0.01f && Hash2D((float)Math.Floor(az * 80.0f), (float)Math.Floor(d.Y * 120.0f)) > 0.72f)
                                {
                                    col += windowGlowCol * 0.4f;
                                }
                            }
                        }
                        else
                        {
                            // Lower hemisphere: asphalt/concrete ground bounce with subtle horizon fog fade
                            float t = (float)Math.Pow(Math.Min(1.0f, -d.Y), 0.45);
                            float n = (ValueNoise2D(d.X * 6.0f, d.Z * 6.0f) - 0.5f) * 0.12f;
                            Vector3 g = groundCol * (1.0f + n);
                            col = Vector3.Lerp(horizonCol * 0.58f, g, t);
                        }

                        // Sun halo + crisp disc aligned to current sun direction
                        float sunDot = Math.Max(0.0f, Vector3.Dot(d, sunDirCube));
                        if (sunElev >= 0.0f)
                        {
                            float halo = (float)Math.Pow(sunDot, 12.0) * 0.35f + (float)Math.Pow(sunDot, 64.0) * 0.55f;
                            float disc = (float)Math.Pow(sunDot, 900.0) * 1.4f;
                            col += sunCol * (halo + disc) * dayFactor;
                        }

                        int idx = (y * w + x) * 4;
                        mip0[idx + 0] = FloatToByte(col.X);
                        mip0[idx + 1] = FloatToByte(col.Y);
                        mip0[idx + 2] = FloatToByte(col.Z);
                        mip0[idx + 3] = 255;
                    }
                }

                subresources[face * EnvCubeMips + 0] = mip0;

                // Generate mip chain with 2x2 box filter for smooth roughness reflections
                byte[] prev = mip0;
                int pw = w;
                int ph = h;
                for (int mip = 1; mip < EnvCubeMips; mip++)
                {
                    int mw = Math.Max(1, pw / 2);
                    int mh = Math.Max(1, ph / 2);
                    byte[] cur = new byte[mw * mh * 4];
                    for (int my = 0; my < mh; my++)
                    {
                        for (int mx = 0; mx < mw; mx++)
                        {
                            int r = 0, g = 0, b = 0;
                            for (int dy = 0; dy < 2; dy++)
                            {
                                for (int dx = 0; dx < 2; dx++)
                                {
                                    int sx = Math.Min(pw - 1, mx * 2 + dx);
                                    int sy = Math.Min(ph - 1, my * 2 + dy);
                                    int sidx = (sy * pw + sx) * 4;
                                    r += prev[sidx + 0];
                                    g += prev[sidx + 1];
                                    b += prev[sidx + 2];
                                }
                            }
                            int didx = (my * mw + mx) * 4;
                            cur[didx + 0] = (byte)(r >> 2);
                            cur[didx + 1] = (byte)(g >> 2);
                            cur[didx + 2] = (byte)(b >> 2);
                            cur[didx + 3] = 255;
                        }
                    }
                    subresources[face * EnvCubeMips + mip] = cur;
                    prev = cur;
                    pw = mw;
                    ph = mh;
                }
            }

            return subresources;
        }

        private void InitDefaultEnvCubemap(Vector3 sunDirWorld, Vector3 zenithCol, Vector3 horizonCol, Vector3 groundCol, Vector3 sunCol)
        {
            if (deviceRef == null) return;
            try
            {
                byte[][] data = BuildEnvCubemapData(sunDirWorld, zenithCol, horizonCol, groundCol, sunCol);
                DataBox[] boxes = new DataBox[data.Length];
                System.Runtime.InteropServices.GCHandle[] pins = new System.Runtime.InteropServices.GCHandle[data.Length];
                try
                {
                    for (int face = 0; face < 6; face++)
                    {
                        int mw = EnvCubeSize;
                        for (int mip = 0; mip < EnvCubeMips; mip++)
                        {
                            int idx = face * EnvCubeMips + mip;
                            pins[idx] = System.Runtime.InteropServices.GCHandle.Alloc(data[idx], System.Runtime.InteropServices.GCHandleType.Pinned);
                            int rowPitch = Math.Max(1, mw) * 4;
                            int slicePitch = rowPitch * Math.Max(1, mw);
                            boxes[idx] = new DataBox(pins[idx].AddrOfPinnedObject(), rowPitch, slicePitch);
                            mw = Math.Max(1, mw / 2);
                        }
                    }

                    var desc = new Texture2DDescription()
                    {
                        Width = EnvCubeSize,
                        Height = EnvCubeSize,
                        MipLevels = EnvCubeMips,
                        ArraySize = 6,
                        Format = Format.R8G8B8A8_UNorm,
                        SampleDescription = new SampleDescription(1, 0),
                        Usage = ResourceUsage.Default,
                        BindFlags = BindFlags.ShaderResource,
                        CpuAccessFlags = CpuAccessFlags.None,
                        OptionFlags = ResourceOptionFlags.TextureCube
                    };
                    var newTex = new Texture2D(deviceRef, desc, boxes);
                    var srvDesc = new ShaderResourceViewDescription()
                    {
                        Format = Format.R8G8B8A8_UNorm,
                        Dimension = SharpDX.Direct3D.ShaderResourceViewDimension.TextureCube,
                        TextureCube = new ShaderResourceViewDescription.TextureCubeResource()
                        {
                            MipLevels = EnvCubeMips,
                            MostDetailedMip = 0
                        }
                    };
                    var newSrv = new ShaderResourceView(deviceRef, newTex, srvDesc);

                    if (defaultEnvCubeSRV != null) defaultEnvCubeSRV.Dispose();
                    if (defaultEnvCubeTex != null) defaultEnvCubeTex.Dispose();
                    defaultEnvCubeTex = newTex;
                    defaultEnvCubeSRV = newSrv;
                    lastEnvSunDir = sunDirWorld;
                    lastEnvZenith = zenithCol;
                    lastEnvHorizon = horizonCol;
                    lastEnvGround = groundCol;
                    defaultEnvCubeInited = true;
                }
                finally
                {
                    for (int i = 0; i < pins.Length; i++)
                    {
                        if (pins[i].IsAllocated) pins[i].Free();
                    }
                }
            }
            catch { }
        }

        public void UpdateDefaultEnvCubemap(DeviceContext context, ShaderGlobalLights lights, Weather weather)
        {
            if (deviceRef == null || context == null) return;

            Vector3 sunDir = lights?.Params.LightDir ?? new Vector3(0.45f, -0.55f, 0.70f);
            if (sunDir.LengthSquared() < 0.0001f) sunDir = new Vector3(0.45f, -0.55f, 0.70f);
            sunDir.Normalize();

            Vector3 zenith = new Vector3(0.20f, 0.44f, 0.78f);
            Vector3 horizon = new Vector3(0.76f, 0.84f, 0.92f);
            Vector3 ground = new Vector3(0.22f, 0.21f, 0.20f);
            Vector3 sunCol = new Vector3(1.0f, 0.95f, 0.85f);

            if (weather != null && weather.Inited)
            {
                Vector3 wz = weather.CurrentValues.skyZenithCol.XYZ();
                Vector3 we = weather.CurrentValues.skyAzimuthEastCol.XYZ();
                Vector3 ww = weather.CurrentValues.skyAzimuthWestCol.XYZ();
                Vector3 wg = weather.CurrentValues.lightNaturalAmbDown.XYZ();
                Vector3 ws = weather.CurrentValues.lightDirCol.XYZ();
                if (wz.LengthSquared() > 0.001f) zenith = Vector3.Clamp(wz, Vector3.Zero, Vector3.One);
                Vector3 wh = (we + ww) * 0.5f;
                if (wh.LengthSquared() > 0.001f) horizon = Vector3.Clamp(wh, Vector3.Zero, Vector3.One);
                if (wg.LengthSquared() > 0.001f) ground = Vector3.Clamp(wg * 0.8f, new Vector3(0.06f), new Vector3(0.55f));
                if (ws.LengthSquared() > 0.001f) sunCol = Vector3.Clamp(ws, Vector3.Zero, new Vector3(1.5f));
            }

            if (defaultEnvCubeInited &&
                Vector3.DistanceSquared(sunDir, lastEnvSunDir) < 0.005f &&
                Vector3.DistanceSquared(zenith, lastEnvZenith) < 0.005f &&
                Vector3.DistanceSquared(horizon, lastEnvHorizon) < 0.005f &&
                Vector3.DistanceSquared(ground, lastEnvGround) < 0.005f)
            {
                return;
            }

            try
            {
                byte[][] data = BuildEnvCubemapData(sunDir, zenith, horizon, ground, sunCol);
                if (defaultEnvCubeTex == null)
                {
                    InitDefaultEnvCubemap(sunDir, zenith, horizon, ground, sunCol);
                    return;
                }
                for (int face = 0; face < 6; face++)
                {
                    int mw = EnvCubeSize;
                    for (int mip = 0; mip < EnvCubeMips; mip++)
                    {
                        int idx = face * EnvCubeMips + mip;
                        int rowPitch = Math.Max(1, mw) * 4;
                        var handle = System.Runtime.InteropServices.GCHandle.Alloc(data[idx], System.Runtime.InteropServices.GCHandleType.Pinned);
                        try
                        {
                            context.UpdateSubresource(new DataBox(handle.AddrOfPinnedObject(), rowPitch, rowPitch * Math.Max(1, mw)), defaultEnvCubeTex, idx);
                        }
                        finally
                        {
                            handle.Free();
                        }
                        mw = Math.Max(1, mw / 2);
                    }
                }
                lastEnvSunDir = sunDir;
                lastEnvZenith = zenith;
                lastEnvHorizon = horizon;
                lastEnvGround = ground;
            }
            catch { }
        }

        private void InitInstGlobalVars()
        {
            var m0 = Matrix3x3.RotationZ(0.00f * (float)Math.PI);
            var m1 = Matrix3x3.RotationZ(0.25f * (float)Math.PI);
            var m2 = Matrix3x3.RotationZ(0.50f * (float)Math.PI);
            var m3 = Matrix3x3.RotationZ(0.75f * (float)Math.PI);
            var m4 = Matrix3x3.RotationZ(1.00f * (float)Math.PI);
            var m5 = Matrix3x3.RotationZ(1.25f * (float)Math.PI);
            var m6 = Matrix3x3.RotationZ(1.50f * (float)Math.PI);
            var m7 = Matrix3x3.RotationZ(1.75f * (float)Math.PI);

            InstGlobalVars.Vars.M0.Row1 = new Vector4(m0.Row1, 1);
            InstGlobalVars.Vars.M0.Row2 = new Vector4(m0.Row2, 1);
            InstGlobalVars.Vars.M0.Row3 = new Vector4(m0.Row3, 1);
            InstGlobalVars.Vars.M1.Row1 = new Vector4(m1.Row1, 1);
            InstGlobalVars.Vars.M1.Row2 = new Vector4(m1.Row2, 1);
            InstGlobalVars.Vars.M1.Row3 = new Vector4(m1.Row3, 1);
            InstGlobalVars.Vars.M2.Row1 = new Vector4(m2.Row1, 1);
            InstGlobalVars.Vars.M2.Row2 = new Vector4(m2.Row2, 1);
            InstGlobalVars.Vars.M2.Row3 = new Vector4(m2.Row3, 1);
            InstGlobalVars.Vars.M3.Row1 = new Vector4(m3.Row1, 1);
            InstGlobalVars.Vars.M3.Row2 = new Vector4(m3.Row2, 1);
            InstGlobalVars.Vars.M3.Row3 = new Vector4(m3.Row3, 1);
            InstGlobalVars.Vars.M4.Row1 = new Vector4(m4.Row1, 1);
            InstGlobalVars.Vars.M4.Row2 = new Vector4(m4.Row2, 1);
            InstGlobalVars.Vars.M4.Row3 = new Vector4(m4.Row3, 1);
            InstGlobalVars.Vars.M5.Row1 = new Vector4(m5.Row1, 1);
            InstGlobalVars.Vars.M5.Row2 = new Vector4(m5.Row2, 1);
            InstGlobalVars.Vars.M5.Row3 = new Vector4(m5.Row3, 1);
            InstGlobalVars.Vars.M6.Row1 = new Vector4(m6.Row1, 1);
            InstGlobalVars.Vars.M6.Row2 = new Vector4(m6.Row2, 1);
            InstGlobalVars.Vars.M6.Row3 = new Vector4(m6.Row3, 1);
            InstGlobalVars.Vars.M7.Row1 = new Vector4(m7.Row1, 1);
            InstGlobalVars.Vars.M7.Row2 = new Vector4(m7.Row2, 1);
            InstGlobalVars.Vars.M7.Row3 = new Vector4(m7.Row3, 1);

        }


        private void SetVertexShader(DeviceContext context, VertexType type)
        {
            VertexShader vs = basicvspnct;
            switch (type)
            {
                case VertexType.Default:
                case VertexType.PNCH2:
                    vs = basicvspnct;
                    break;
                case VertexType.PNCTT:
                    vs = basicvspnctt;
                    break;
                case VertexType.PNCTTT:
                    vs = basicvspncttt;
                    break;
                case VertexType.PNCCT:
                    vs = basicvspncct;
                    break;
                case VertexType.PNCCTT://not used?
                    vs = basicvspncctt;
                    break;
                case VertexType.PNCCTTTT://not used?
                    vs = basicvspnccttt;
                    break;
                case VertexType.DefaultEx:
                case VertexType.PCCH2H4:
                    vs = basicvspnctx;
                    break;
                case VertexType.PNCCTX:
                    vs = basicvspncctx;
                    break;
                case VertexType.PNCTTX:
                    vs = basicvspncttx;
                    break;
                case VertexType.PNCCTTX://not used?
                case VertexType.PNCCTTX_2://not used?
                    vs = basicvspnccttx;
                    break;

                case VertexType.PNCTTTX:
                case VertexType.PNCTTTX_2:
                case VertexType.PNCTTTX_3:
                case VertexType.PNCTTTTX: //not using last texcoords!
                    vs = basicvspnctttx;
                    break;

                case VertexType.PNCCTTTX://not used?
                    vs = basicvspncctttx;
                    break;

                case VertexType.PBBNCT:
                    vs = basicvspbbnct;
                    break;
                case VertexType.PBBNCTT:
                    vs = basicvspbbnctt;
                    break;
                case VertexType.PBBNCTTT:
                    vs = basicvspbbncttt;
                    break;
                case VertexType.PBBNCCT:
                    vs = basicvspbbncct;
                    break;
                case VertexType.PBBNCCTT://todo
                    vs = basicvspbbncct;
                    break;
                case VertexType.PBBNCTX:
                    vs = basicvspbbnctx;
                    break;
                case VertexType.PBBNCCTX:
                    vs = basicvspbbncctx;
                    break;
                case VertexType.PBBNCTTX:
                    vs = basicvspbbncttx;
                    break;
                case VertexType.PBBNCCTTX:
                    vs = basicvspbbnccttx;
                    break;
                case VertexType.PBBNCTTTX:
                    vs = basicvspbbncttx;//TODO
                    break;

                default:
                    break;

            }
            context.VertexShader.Set(vs);
        }


        public override void SetShader(DeviceContext context)
        {
            context.PixelShader.Set(Deferred ? basicpsdef : basicps);
        }

        public override bool SetInputLayout(DeviceContext context, VertexType type)
        {
            InputLayout l;
            if (layouts.TryGetValue(type, out l))
            {
                SetVertexShader(context, type);
                context.InputAssembler.InputLayout = l;
                return true;
            }
            return false;
        }

        public override void SetSceneVars(DeviceContext context, Camera camera, Shadowmap shadowmap, ShaderGlobalLights lights)
        {
            uint rendermode = 0;
            uint rendermodeind = 1;

            SpecularEnable = lights.SpecularEnabled;

            switch (RenderMode)
            {
                case WorldRenderMode.VertexNormals:
                    rendermode = 1;
                    break;
                case WorldRenderMode.VertexTangents:
                    rendermode = 2;
                    break;
                case WorldRenderMode.VertexColour:
                    rendermode = 3;
                    rendermodeind = (uint)RenderVertexColourIndex;
                    break;
                case WorldRenderMode.TextureCoord:
                    rendermode = 4;
                    rendermodeind = (uint)RenderTextureCoordIndex;
                    break;
                case WorldRenderMode.SingleTexture:
                    rendermode = 8;//direct mode
                    break;
            }


            VSSceneVars.Vars.ViewProj = Matrix.Transpose(camera.ViewProjMatrix);
            VSSceneVars.Vars.WindVector = WindVector;
            VSSceneVars.Update(context);
            VSSceneVars.SetVSCBuffer(context, 0);

            PSSceneVars.Vars.GlobalLights = lights.Params;
            PSSceneVars.Vars.EnableShadows = (shadowmap != null) ? 1u : 0u;
            PSSceneVars.Vars.RenderMode = rendermode;
            PSSceneVars.Vars.RenderModeIndex = rendermodeind;
            PSSceneVars.Vars.RenderSamplerCoord = (uint)RenderTextureSamplerCoord;
            PSSceneVars.Update(context);
            PSSceneVars.SetPSCBuffer(context, 0);

            if (shadowmap != null)
            {
                shadowmap.SetFinalRenderResources(context);
            }

            if (!InstGlobalVars.Flag) //on the first frame, update the instance globals
            {
                InstGlobalVars.Update(context);
                InstGlobalVars.Flag = true;
            }

        }

        public override void SetEntityVars(DeviceContext context, ref RenderableInst rend)
        {
            VSEntityVars.Vars.CamRel = new Vector4(rend.CamRel, 0.0f);
            VSEntityVars.Vars.Orientation = rend.Orientation;
            VSEntityVars.Vars.Scale = rend.Scale;
            VSEntityVars.Vars.HasSkeleton = rend.Renderable.HasSkeleton ? 1u : 0;
            VSEntityVars.Vars.HasTransforms = rend.Renderable.HasTransforms ? 1u : 0;
            VSEntityVars.Vars.TintPaletteIndex = rend.TintPaletteIndex;
            VSEntityVars.Vars.IsInstanced = 0;
            VSEntityVars.Update(context);
            VSEntityVars.SetVSCBuffer(context, 2);
        }

        public override void SetModelVars(DeviceContext context, RenderableModel model)
        {
            if ((model.Owner.Skeleton?.BoneTransforms != null) && (model.Owner.Skeleton.BoneTransforms.Length > 0))
            {
                SetBoneMatrices(context, model.Owner.Skeleton.BoneTransforms);
                defaultBoneMatricesBound = false;
            }
            else if (!defaultBoneMatricesBound)
            {
                SetBoneMatrices(context, defaultBoneMatrices);
                defaultBoneMatricesBound = true;
            }
            if (model.Owner.Cloth?.Vertices != null)
            {
                SetClothVertices(context, model.Owner.Cloth.Vertices);
            }

            if (!model.UseTransform) return;
            VSModelVars.Vars.Transform = Matrix.Transpose(model.Transform);
            VSModelVars.Update(context);
            VSModelVars.SetVSCBuffer(context, 3);
        }

        public override void SetGeomVars(DeviceContext context, RenderableGeometry geom)
        {
            RenderableTexture texture = null;
            RenderableTexture texture2 = null;
            RenderableTexture tintpal = null;
            RenderableTexture bumptex = null;
            RenderableTexture spectex = null;
            RenderableTexture detltex = null;
            RenderableTexture envtex = null;
            bool isdistmap = false;

            float tntpalind = 0.0f;
            if ((geom.RenderableTextures != null) && (geom.RenderableTextures.Length > 0))
            {
                if (RenderMode == WorldRenderMode.Default)
                {
                    for (int i = 0; i < geom.RenderableTextures.Length; i++)
                    {
                        var itex = geom.RenderableTextures[i];
                        if (geom.HDTextureEnable)
                        {
                            var hdtex = geom.RenderableTexturesHD[i];
                            if ((hdtex != null) && (hdtex.IsLoaded))
                            {
                                itex = hdtex;
                            }
                        }
                        var ihash = geom.TextureParamHashes[i];
                        if (itex == null) continue;
                        if (itex.Key?.NameHash == 1678728908 /*"blank"*/) continue;
                        switch (ihash)
                        {
                            case ShaderParamNames.DiffuseSampler:
                            case ShaderParamNames.PlateBgSampler:
                                texture = itex;
                                break;
                            case ShaderParamNames.BumpSampler:
                            case ShaderParamNames.PlateBgBumpSampler:
                                bumptex = itex;
                                break;
                            case ShaderParamNames.SpecSampler:
                                spectex = itex;
                                break;
                            case ShaderParamNames.DetailSampler:
                                detltex = itex;
                                break;
                            case ShaderParamNames.TintPaletteSampler:
                            case ShaderParamNames.TextureSamplerDiffPal:
                                tintpal = itex;
                                if (tintpal.Key != null)
                                {
                                    //this is slightly dodgy but VSEntityVars should have the correct value in it...
                                    tntpalind = (VSEntityVars.Vars.TintPaletteIndex + 0.5f) / tintpal.Key.Height;
                                }
                                break;
                            case ShaderParamNames.distanceMapSampler:
                                texture = itex;
                                isdistmap = true;
                                break;
                            case ShaderParamNames.DiffuseSampler2:
                            case ShaderParamNames.DiffuseExtraSampler:
                                texture2 = itex;
                                break;
                            case ShaderParamNames.EnvironmentSampler:
                                envtex = itex;
                                break;
                            case ShaderParamNames.heightSampler:
                            //case MetaName.SnowSampler0:
                            //case MetaName.SnowSampler1:
                            //case MetaName.DiffuseSampler3:
                            //case MetaName.DirtSampler:
                            //case MetaName.DirtBumpSampler:
                                break;
                            case ShaderParamNames.FlowSampler:
                            case ShaderParamNames.FogSampler:
                            case ShaderParamNames.FoamSampler:
                                if (texture == null) texture = itex;
                                break;
                            default:
                                if (texture == null) texture = itex;
                                break;
                        }
                    }
                }
                else if (RenderMode == WorldRenderMode.SingleTexture)
                {
                    for (int i = 0; i < geom.RenderableTextures.Length; i++)
                    {
                        var itex = geom.RenderableTextures[i];
                        var ihash = geom.TextureParamHashes[i];
                        if (ihash == RenderTextureSampler)
                        {
                            texture = itex;
                            break;
                        }
                    }
                }
            }


            bool usediff = ((texture != null) && (texture.ShaderResourceView != null));
            bool usediff2 = ((texture2 != null) && (texture2.ShaderResourceView != null));
            bool usebump = ((bumptex != null) && (bumptex.ShaderResourceView != null));
            bool usespec = ((spectex != null) && (spectex.ShaderResourceView != null));
            bool usedetl = ((detltex != null) && (detltex.ShaderResourceView != null));
            bool usetint = ((tintpal != null) && (tintpal.ShaderResourceView != null));

            uint tintflag = 0;
            if (usetint) tintflag = 1;

            Vector4 textureAlphaMask = Vector4.Zero;
            uint decalflag = DecalMode ? 1u : 0u;
            uint windflag = geom.EnableWind ? 1u : 0u;
            uint emflag = geom.IsEmissive ? 1u : 0u;
            uint pstintflag = tintflag;
            var shaderName = geom.DrawableGeom.Shader.Name;
            var shaderFile = geom.DrawableGeom.Shader.FileName;
            switch (shaderFile.Hash)
            {
                case 2245870123: //trees_normal_diffspec_tnt.sps
                case 3334613197: //trees_tnt.sps
                case 1229591973://{trees_normal_spec_tnt.sps}
                    if (usetint) tintflag = 2; //use 2nd vertex colour channel for tint...
                    break;
                case 3267631682: //weapon_normal_spec_detail_tnt.sps
                case 14185869:   //weapon_normal_spec_tnt.sps
                    break; //regular tinting?
                case 231364109: //weapon_normal_spec_cutout_palette.sps
                case 3294641629://weapon_normal_spec_detail_palette.sps
                case 731050667: //weapon_normal_spec_palette.sps
                    if (usetint) { tintflag = 0; pstintflag = 2; } //use diffuse sampler alpha for tint lookup!
                    break;
                case 341123999://{decal_normal_only.sps}
                case 2706821972://{mirror_decal.sps}
                case 2457676400://{reflect_decal.sps}
                    decalflag = 3;
                    break;
                case 3880384844://{decal_spec_only.sps}
                case 2842248626://{spec_decal.sps}
                    decalflag = 4;
                    break;
                case 600733812://{decal_amb_only.sps}
                    //if (RenderMode == WorldRenderMode.Default) usediff = false;
                    break;
                case 2655725442://{decal_dirt.sps}
                    textureAlphaMask = geom.DirtDecalMask;
                    decalflag = 2;
                    break;
            }

            if (VSEntityVars.Vars.IsInstanced>0)
            {
                pstintflag = 1;
                switch (shaderFile.Hash)
                {
                    case 916743331: //{grass_batch.sps}
                        windflag = 1;
                        break;
                    case 3833671083://{normal_spec_batch.sps}
                        windflag = 0;
                        break;
                    default:
                        break;
                }
            }


            PSGeomVars.Vars.EnableTexture = (usediff ? 1u : 0u) + (usediff2 ? 2u : 0u);
            PSGeomVars.Vars.EnableTint = pstintflag;
            PSGeomVars.Vars.EnableNormalMap = usebump ? 1u : 0u;
            PSGeomVars.Vars.EnableSpecMap = usespec ? 1u : 0u;
            PSGeomVars.Vars.EnableDetailMap = usedetl ? 1u : 0u;
            PSGeomVars.Vars.IsDecal = decalflag;
            PSGeomVars.Vars.IsEmissive = emflag;
            PSGeomVars.Vars.IsDistMap = isdistmap ? 1u : 0u;
            PSGeomVars.Vars.bumpiness = geom.bumpiness;
            PSGeomVars.Vars.AlphaScale = isdistmap ? 1.0f : AlphaScale;
            PSGeomVars.Vars.HardAlphaBlend = 0.0f; //todo: cutouts flag!
            PSGeomVars.Vars.useTessellation = 0.0f;
            PSGeomVars.Vars.detailSettings = geom.detailSettings;
            PSGeomVars.Vars.specMapIntMask = geom.specMapIntMask;
            PSGeomVars.Vars.specularIntensityMult = SpecularEnable ? geom.specularIntensityMult : 0.0f;
            PSGeomVars.Vars.specularFalloffMult = geom.specularFalloffMult;
            PSGeomVars.Vars.specularFresnel = geom.specularFresnel;
            PSGeomVars.Vars.wetnessMultiplier = geom.wetnessMultiplier;
            uint enableEnvMap = 0u;
            float reflPower = 0.0f;
            uint envMapMode = geom.IsMirrorReflection ? 2u : (geom.IsGlassReflection ? 1u : 0u);
            float envMapGloss = geom.IsMirrorReflection ? 0.0f : (geom.IsGlassReflection ? 0.08f : 0.15f);
            ShaderResourceView env2DSrv = null;
            ShaderResourceView envCubeSrv = null;

            if (ReflectionsEnable && RenderMode == WorldRenderMode.Default)
            {
                bool hasCustomEnv = (envtex != null) && (envtex.ShaderResourceView != null);
                bool canForceCube = ForceGtaCubemap && (defaultEnvCubeSRV != null) &&
                    (geom.HasReflection || (!geom.IsEmissive && geom.specularIntensityMult > 0.05f));

                if (canForceCube)
                {
                    envCubeSrv = defaultEnvCubeSRV;
                    enableEnvMap = 2u;
                }
                else if (hasCustomEnv)
                {
                    if (envtex.IsCubemap)
                    {
                        envCubeSrv = envtex.ShaderResourceView;
                        enableEnvMap = 2u;
                    }
                    else if (geom.UseCubemapReflection)
                    {
                        env2DSrv = envtex.ShaderResourceView;
                        enableEnvMap = 3u;
                    }
                    else
                    {
                        env2DSrv = envtex.ShaderResourceView;
                        enableEnvMap = 1u;
                    }
                }
                else if (geom.HasReflection && (defaultEnvCubeSRV != null))
                {
                    envCubeSrv = defaultEnvCubeSRV;
                    enableEnvMap = 2u;
                }

                if (enableEnvMap > 0u)
                {
                    if (geom.reflectivePower > 0.001f)
                    {
                        reflPower = geom.reflectivePower;
                    }
                    else if (geom.IsMirrorReflection)
                    {
                        reflPower = 0.90f;
                    }
                    else if (geom.IsGlassReflection)
                    {
                        reflPower = 0.55f;
                    }
                    else if (geom.HasReflection)
                    {
                        reflPower = 0.45f;
                    }
                    else
                    {
                        reflPower = Math.Min(0.35f, geom.specularIntensityMult * 0.45f);
                    }
                }
            }

            PSGeomVars.Vars.SpecOnly = geom.SpecOnly ? 1u : 0u;
            PSGeomVars.Vars.TextureAlphaMask = textureAlphaMask;
            PSGeomVars.Vars.EnableEnvMap = enableEnvMap;
            PSGeomVars.Vars.ReflectivePower = reflPower;
            PSGeomVars.Vars.EnvMapMode = envMapMode;
            PSGeomVars.Vars.EnvMapGloss = envMapGloss;
            PSGeomVars.Update(context);
            PSGeomVars.SetPSCBuffer(context, 2);

            VSGeomVars.Vars.EnableTint = tintflag;
            VSGeomVars.Vars.TintYVal = tntpalind;
            VSGeomVars.Vars.IsDecal = DecalMode ? 1u : 0u;
            VSGeomVars.Vars.EnableWind = windflag;
            VSGeomVars.Vars.WindOverrideParams = geom.WindOverrideParams;
            VSGeomVars.Vars.globalAnimUV0 = geom.globalAnimUV0;
            VSGeomVars.Vars.globalAnimUV1 = geom.globalAnimUV1;
            VSGeomVars.Update(context);
            VSGeomVars.SetVSCBuffer(context, 4);

            context.VertexShader.SetSampler(0, geom.IsFragment ? texsamplertntyft : texsamplertnt);
            context.PixelShader.SetSampler(0, AnisotropicFilter ? texsampleranis : texsampler);
            if (usediff)
            {
                texture.SetPSResource(context, 0);
            }
            if (usebump)
            {
                bumptex.SetPSResource(context, 2);
            }
            if (usespec)
            {
                spectex.SetPSResource(context, 3);
            }
            if (usedetl)
            {
                detltex.SetPSResource(context, 4);
            }
            if (usediff2)
            {
                texture2.SetPSResource(context, 5);
            }
            if (usetint)
            {
                tintpal.SetVSResource(context, 0);
            }
            if (pstintflag == 2)
            {
                tintpal.SetPSResource(context, 6);
            }
            if (enableEnvMap > 0u)
            {
                context.PixelShader.SetSampler(2, envsampler);
                if (env2DSrv != null)
                {
                    context.PixelShader.SetShaderResource(7, env2DSrv);
                }
                if (envCubeSrv != null)
                {
                    context.PixelShader.SetShaderResource(8, envCubeSrv);
                }
            }


            if (geom.BoneTransforms != null)
            {
                SetBoneMatrices(context, geom.BoneTransforms);
                defaultBoneMatricesBound = false;
            }

        }

        public void SetBoneMatrices(DeviceContext context, Matrix3_s[] matrices)
        {
            BoneMatrices.Update(context, matrices);
            BoneMatrices.SetVSCBuffer(context, 7);
        }

        public void SetClothVertices(DeviceContext context, Vector4[] vertices)
        {
            ClothVertices.Update(context, vertices);
            ClothVertices.SetVSCBuffer(context, 8);
        }


        public void SetInstanceVars(DeviceContext context, RenderableInstanceBatch batch)
        {
            var gb = batch.Key;

            // sanity check
            if (batch.GrassInstanceBuffer == null)
                return;

            VSEntityVars.Vars.CamRel = new Vector4(batch.CamRel, 0.0f);
            VSEntityVars.Vars.Orientation = Quaternion.Identity;
            VSEntityVars.Vars.Scale = Vector3.One;
            VSEntityVars.Vars.HasSkeleton = 0;
            VSEntityVars.Vars.HasTransforms = 0;
            VSEntityVars.Vars.TintPaletteIndex = 0;
            VSEntityVars.Vars.IsInstanced = 1;
            VSEntityVars.Update(context);
            VSEntityVars.SetVSCBuffer(context, 2);

            InstGlobalVars.SetVSCBuffer(context, 5);

            InstLocalVars.Vars.vecBatchAabbMin = batch.AABBMin;
            InstLocalVars.Vars.vecBatchAabbDelta = batch.AABBMax - batch.AABBMin;
            InstLocalVars.Vars.vecPlayerPos = new Vector4(batch.Position - batch.CamRel, 1.0f);
            InstLocalVars.Vars._vecCollParams = new Vector2(2.0f, -3.0f);//range, offset
            InstLocalVars.Vars.fadeAlphaDistUmTimer = new Vector4(0.0f);
            InstLocalVars.Vars.uMovementParams = new Vector4(0.0f);
            InstLocalVars.Vars._fakedGrassNormal = new Vector4(Vector3.Normalize(-batch.CamRel), 0.0f);
            InstLocalVars.Vars.gScaleRange = gb.Batch.ScaleRange;
            InstLocalVars.Vars.gWindBendingGlobals = new Vector4(WindVector.X, WindVector.Y, 1.0f, 1.0f);
            InstLocalVars.Vars.gWindBendScaleVar = new Vector2(WindVector.Z, WindVector.W);
            InstLocalVars.Vars.gAlphaTest = 0.0f;
            InstLocalVars.Vars.gAlphaToCoverageScale = 1.0f;
            InstLocalVars.Vars.gLodFadeInstRange = new Vector3(gb.Batch.LodInstFadeRange, gb.Batch.LodFadeStartDist, gb.Batch.lodDist);
            InstLocalVars.Vars.gUseComputeShaderOutputBuffer = 0;
            InstLocalVars.Update(context);
            InstLocalVars.SetVSCBuffer(context, 6);


            context.VertexShader.SetShaderResource(2, batch.GrassInstanceBuffer.SRV);
        }


        public void RenderBoundGeom(DeviceContext context, RenderableBoundGeometryInst inst)
        {


            VSEntityVars.Vars.CamRel = new Vector4(inst.Inst.CamRel, 0.0f);
            VSEntityVars.Vars.Orientation = inst.Inst.Orientation;
            VSEntityVars.Vars.Scale = inst.Inst.Scale;
            VSEntityVars.Vars.HasSkeleton = 0;
            VSEntityVars.Vars.HasTransforms = 0; //todo! bounds transforms..?
            VSEntityVars.Vars.TintPaletteIndex = 0;
            VSEntityVars.Vars.IsInstanced = 0;
            VSEntityVars.Update(context);
            VSEntityVars.SetVSCBuffer(context, 2);

            PSGeomVars.Vars.EnableTexture = 0;
            PSGeomVars.Vars.EnableTint = 0;
            PSGeomVars.Vars.EnableNormalMap = 0;
            PSGeomVars.Vars.EnableSpecMap = 0;
            PSGeomVars.Vars.EnableDetailMap = 0;
            PSGeomVars.Vars.IsDecal = 0;
            PSGeomVars.Vars.IsEmissive = 0;
            PSGeomVars.Vars.IsDistMap = 0;
            PSGeomVars.Vars.bumpiness = 0;
            PSGeomVars.Vars.AlphaScale = 1;
            PSGeomVars.Vars.HardAlphaBlend = 0;
            PSGeomVars.Vars.useTessellation = 0;
            PSGeomVars.Vars.detailSettings = Vector4.Zero;
            PSGeomVars.Vars.specMapIntMask = Vector3.Zero;
            PSGeomVars.Vars.specularIntensityMult = 1.0f;
            PSGeomVars.Vars.specularFalloffMult = 1.0f;
            PSGeomVars.Vars.specularFresnel = 1.0f;
            PSGeomVars.Vars.wetnessMultiplier = 0.0f;
            PSGeomVars.Vars.SpecOnly = 0;
            PSGeomVars.Vars.TextureAlphaMask = Vector4.Zero;
            PSGeomVars.Vars.EnableEnvMap = 0;
            PSGeomVars.Vars.ReflectivePower = 0.0f;
            PSGeomVars.Vars.EnvMapMode = 0;
            PSGeomVars.Vars.EnvMapGloss = 0.0f;
            PSGeomVars.Update(context);
            PSGeomVars.SetPSCBuffer(context, 2);

            VSGeomVars.Vars.EnableTint = 0;
            VSGeomVars.Vars.TintYVal = 0.0f;
            VSGeomVars.Vars.IsDecal = 0;
            VSGeomVars.Vars.EnableWind = 0;
            VSGeomVars.Vars.WindOverrideParams = Vector4.Zero;
            VSGeomVars.Vars.globalAnimUV0 = new Vector4(1.0f, 0.0f, 0.0f, 0.0f);
            VSGeomVars.Vars.globalAnimUV1 = new Vector4(0.0f, 1.0f, 0.0f, 0.0f);
            VSGeomVars.Update(context);
            VSGeomVars.SetVSCBuffer(context, 4);


            if (inst.Geom.VertexBuffer != null) //render the triangles
            {
                SetVertexShader(context, VertexType.Default);
                SetInputLayout(context, VertexType.Default);
                inst.Geom.RenderTriangles(context);
            }

            //render the boxes
            if (inst.Geom.BoxBuffer != null)
            {
                context.VertexShader.Set(basicvsbox);
                context.VertexShader.SetShaderResource(1, inst.Geom.BoxBuffer.SRV);
                cube.DrawInstanced(context, inst.Geom.BoxBuffer.StructCount);
            }

            //render the spheres
            if (inst.Geom.SphereBuffer != null)
            {
                context.VertexShader.Set(basicvssphere);
                context.VertexShader.SetShaderResource(1, inst.Geom.SphereBuffer.SRV);
                sphere.DrawInstanced(context, inst.Geom.SphereBuffer.StructCount);
            }

            //render the capsules
            if (inst.Geom.CapsuleBuffer != null)
            {
                context.VertexShader.Set(basicvscapsule);
                context.VertexShader.SetShaderResource(1, inst.Geom.CapsuleBuffer.SRV);
                capsule.DrawInstanced(context, inst.Geom.CapsuleBuffer.StructCount);
            }

            //render the cylinders
            if (inst.Geom.CylinderBuffer != null)
            {
                context.VertexShader.Set(basicvscylinder);
                context.VertexShader.SetShaderResource(1, inst.Geom.CylinderBuffer.SRV);
                cylinder.DrawInstanced(context, inst.Geom.CylinderBuffer.StructCount);
            }


        }


        public override void UnbindResources(DeviceContext context)
        {
            context.VertexShader.SetConstantBuffer(0, null);
            context.PixelShader.SetConstantBuffer(0, null);
            context.VertexShader.SetConstantBuffer(1, null); //shadowmap
            context.PixelShader.SetConstantBuffer(1, null); //shadowmap
            context.PixelShader.SetShaderResource(1, null);//shadowmap
            context.PixelShader.SetSampler(1, null); //shadowmap
            context.VertexShader.SetConstantBuffer(2, null);
            context.VertexShader.SetConstantBuffer(3, null);
            context.PixelShader.SetConstantBuffer(2, null);
            context.VertexShader.SetConstantBuffer(4, null);
            context.VertexShader.SetConstantBuffer(5, null);
            context.VertexShader.SetConstantBuffer(6, null);
            context.VertexShader.SetSampler(0, null);
            context.PixelShader.SetSampler(0, null);
            context.PixelShader.SetSampler(2, null);
            context.PixelShader.SetShaderResource(0, null);
            context.PixelShader.SetShaderResource(2, null);
            context.PixelShader.SetShaderResource(3, null);
            context.PixelShader.SetShaderResource(4, null);
            context.PixelShader.SetShaderResource(5, null);
            context.PixelShader.SetShaderResource(7, null);
            context.PixelShader.SetShaderResource(8, null);
            context.VertexShader.SetShaderResource(0, null);
            context.VertexShader.SetShaderResource(1, null);
            context.VertexShader.SetShaderResource(2, null);
            context.VertexShader.Set(null);
            context.PixelShader.Set(null);
        }


        public void Dispose()
        {
            if (disposed) return;

            cube.Dispose();
            sphere.Dispose();
            capsule.Dispose();
            cylinder.Dispose();

            texsampler.Dispose();
            texsampleranis.Dispose();
            texsamplertnt.Dispose();
            texsamplertntyft.Dispose();
            envsampler.Dispose();
            if (defaultEnvCubeSRV != null) defaultEnvCubeSRV.Dispose();
            if (defaultEnvCubeTex != null) defaultEnvCubeTex.Dispose();

            foreach (InputLayout layout in layouts.Values)
            {
                layout.Dispose();
            }
            layouts.Clear();

            VSSceneVars.Dispose();
            VSEntityVars.Dispose();
            VSModelVars.Dispose();
            VSGeomVars.Dispose();
            PSSceneVars.Dispose();
            PSGeomVars.Dispose();
            InstGlobalVars.Dispose();
            InstLocalVars.Dispose();
            BoneMatrices.Dispose();
            ClothVertices.Dispose();

            basicps.Dispose();
            basicpsdef.Dispose();
            basicvspnct.Dispose();
            basicvspnctt.Dispose();
            basicvspncttt.Dispose();
            basicvspncct.Dispose();
            basicvspncctt.Dispose();
            basicvspnccttt.Dispose();
            basicvspnctx.Dispose();
            basicvspncctx.Dispose();
            basicvspncttx.Dispose();
            basicvspnccttx.Dispose();
            basicvspnctttx.Dispose();
            basicvspncctttx.Dispose();
            basicvspbbnct.Dispose();
            basicvspbbnctx.Dispose();
            basicvspbbnctt.Dispose();
            basicvspbbncttt.Dispose();
            basicvspbbncct.Dispose();
            basicvspbbncctx.Dispose();
            basicvspbbnccttx.Dispose();
            basicvspbbncttx.Dispose();
            basicvsbox.Dispose();
            basicvssphere.Dispose();
            basicvscapsule.Dispose();
            basicvscylinder.Dispose();

            disposed = true;
        }
    }
}
