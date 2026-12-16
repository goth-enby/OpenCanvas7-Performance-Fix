// SPDX-License-Identifier: MIT
// Copyright (c) 2026 goth-enby
// Clean-Room Standalone Direct3D 11 Compute vs. CPU Brush-Processing Prototype
// Official Repository: https://github.com/goth-enby/OpenCanvas7-Performance-Fix
// Unofficial community research project, unaffiliated with PGN Inc. (portalgraphics).
// Completely standalone and independent of openCanvas (zero proprietary code, zero external/paid dependencies).
// Uses built-in Windows d3d11.dll, dxgi.dll, and d3dcompiler_47.dll (HLSL cs_5_0 Compute Shaders).
//
// Operations evaluated on a 1080x1790 RGBA32F canvas (Painted & Transparent-Edge test layers):
//   - Localized circular brush-mask alpha-aware premultiplied separable Gaussian Blur (H-pass + V-pass)
//   - Direct 2D non-separable Gaussian Blur (25 px comparison)
//   - 128-stamp interactive Lissajous stroke across 4 brush diameters: 25px, 64px, 150px, 250px
// Modes compared apples-to-apples (identical RGBA32F float precision & mathematical kernel):
//   1. CPU_1T        : Clean-room single-threaded CPU reference (golden numerical truth)
//   2. CPU_16T       : Event-driven multi-threaded CPU (Parallel.For across all 16 LPs, zero spin-wait)
//   3. GPU_ROUNDTRIP : D3D11 CS on hardware GPU with per-stamp CPU->GPU upload + GPU->CPU readback
//   4. GPU_RESIDENT  : D3D11 CS on hardware GPU with persistent VRAM canvas + 48-byte uniform per stamp
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GpuBrushBenchApp
{
    #region Documented Win32 Direct3D 11 & DXGI COM Interop
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public long AdapterLuid;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct D3D11_BUFFER_DESC { public uint ByteWidth, Usage, BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }

    [StructLayout(LayoutKind.Sequential)]
    struct D3D11_TEXTURE2D_DESC
    {
        public uint Width, Height, MipLevels, ArraySize, Format;
        public uint SampleCount, SampleQuality;
        public uint Usage, BindFlags, CPUAccessFlags, MiscFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct D3D11_SUBRESOURCE_DATA { public IntPtr pSysMem; public uint SysMemPitch, SysMemSlicePitch; }

    [StructLayout(LayoutKind.Sequential)]
    struct D3D11_MAPPED_SUBRESOURCE { public IntPtr pData; public uint RowPitch, DepthPitch; }

    [StructLayout(LayoutKind.Sequential)]
    struct D3D11_BOX { public uint left, top, front, right, bottom, back; }

    [StructLayout(LayoutKind.Sequential)]
    struct StampCB
    {
        public int OriginX, OriginY, BoxW, BoxH;
        public float CenterX, CenterY, Radius, Sigma;
        public float Strength;
        public int CanvasW, CanvasH, KernelHalf;
    }

    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ID3DBlob { [PreserveSig] IntPtr GetBufferPointer(); [PreserveSig] UIntPtr GetBufferSize(); }

    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDXGIFactory1
    {
        int a(); int b(); int c(); int d();
        [PreserveSig] int EnumAdapters(uint i, out IntPtr ad);
        int e(); int f(); int g(); int h();
        [PreserveSig] int EnumAdapters1(uint i, out IDXGIAdapter1 ad);
        bool IsCurrent();
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDXGIAdapter1
    {
        int a(); int b(); int c(); int d();
        [PreserveSig] int EnumOutputs(uint i, out IntPtr o);
        [PreserveSig] int GetDesc(IntPtr d);
        [PreserveSig] int CheckInterfaceSupport(ref Guid g, out long u);
        [PreserveSig] int GetDesc1(out DXGI_ADAPTER_DESC1 desc);
    }

    // Minimal COM vtable delegates for ID3D11Device & ID3D11DeviceContext (zero external DLLs!)
    static class D3D11Native
    {
        [DllImport("dxgi.dll")] public static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1 factory);
        [DllImport("d3d11.dll")] public static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr sw, uint flags,
            int[] fls, uint nfl, uint sdkVer, out IntPtr dev, out int chosenFL, out IntPtr ctx);
        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        public static extern int D3DCompile([MarshalAs(UnmanagedType.LPStr)] string src, UIntPtr srcLen,
            string srcName, IntPtr defines, IntPtr include, string entryPoint, string target,
            uint flags1, uint flags2, out ID3DBlob code, out ID3DBlob errMsgs);

        // Vtable slot helpers (exact Windows SDK d3d11.h slot indices)
        static T Vt<T>(IntPtr comObj, int slot) where T : class
        {
            IntPtr vtbl = Marshal.ReadIntPtr(comObj);
            IntPtr fn = Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer(fn, typeof(T)) as T;
        }

        // ID3D11Device slots: CreateBuffer=3, CreateTexture2D=5, CreateSRV=7, CreateUAV=8, CreateComputeShader=18
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnCreateBuffer(IntPtr dev, ref D3D11_BUFFER_DESC desc, IntPtr init, out IntPtr buf);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnCreateTex2D(IntPtr dev, ref D3D11_TEXTURE2D_DESC desc, IntPtr init, out IntPtr tex);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnCreateSRV(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr srv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnCreateUAV(IntPtr dev, IntPtr res, IntPtr desc, out IntPtr uav);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnCreateCS(IntPtr dev, IntPtr bc, UIntPtr len, IntPtr link, out IntPtr cs);

        // ID3D11DeviceContext slots:
        // Map=14, Unmap=15, Dispatch=41, CopySubresourceRegion=46, CopyResource=47, UpdateSubresource=48,
        // CSSetSRV=67, CSSetUAV=68, CSSetShader=69, CSSetCB=71, Flush=111
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int FnMap(IntPtr ctx, IntPtr res, uint sub, uint mapType, uint flags, out D3D11_MAPPED_SUBRESOURCE mapped);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnUnmap(IntPtr ctx, IntPtr res, uint sub);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnDispatch(IntPtr ctx, uint x, uint y, uint z);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnCopySubReg(IntPtr ctx, IntPtr dst, uint dstSub, uint dx, uint dy, uint dz, IntPtr src, uint srcSub, ref D3D11_BOX box);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnCopyRes(IntPtr ctx, IntPtr dst, IntPtr src);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnUpdateSub(IntPtr ctx, IntPtr dst, uint dstSub, IntPtr box, IntPtr data, uint rowPitch, uint depthPitch);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnCSSetSRV(IntPtr ctx, uint start, uint num, IntPtr[] srvs);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnCSSetUAV(IntPtr ctx, uint start, uint num, IntPtr[] uavs, IntPtr initCounts);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnCSSetShader(IntPtr ctx, IntPtr cs, IntPtr cls, uint ncls);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnCSSetCB(IntPtr ctx, uint start, uint num, IntPtr[] cbs);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void FnFlush(IntPtr ctx);

        public static IntPtr CreateBuffer(IntPtr dev, D3D11_BUFFER_DESC desc, IntPtr init)
        { IntPtr b; int hr = Vt<FnCreateBuffer>(dev, 3)(dev, ref desc, init, out b); if (hr != 0) throw new Exception("CreateBuffer HR=0x" + hr.ToString("X")); return b; }
        public static IntPtr CreateTex2D(IntPtr dev, D3D11_TEXTURE2D_DESC desc, IntPtr init)
        { IntPtr t; int hr = Vt<FnCreateTex2D>(dev, 5)(dev, ref desc, init, out t); if (hr != 0) throw new Exception("CreateTexture2D HR=0x" + hr.ToString("X")); return t; }
        public static IntPtr CreateSRV(IntPtr dev, IntPtr res)
        { IntPtr s; int hr = Vt<FnCreateSRV>(dev, 7)(dev, res, IntPtr.Zero, out s); if (hr != 0) throw new Exception("CreateSRV HR=0x" + hr.ToString("X")); return s; }
        public static IntPtr CreateUAV(IntPtr dev, IntPtr res)
        { IntPtr u; int hr = Vt<FnCreateUAV>(dev, 8)(dev, res, IntPtr.Zero, out u); if (hr != 0) throw new Exception("CreateUAV HR=0x" + hr.ToString("X")); return u; }
        public static IntPtr CreateCS(IntPtr dev, string hlsl, string entry)
        {
            ID3DBlob code, err;
            int hr = D3DCompile(hlsl, (UIntPtr)hlsl.Length, "BrushShaders.hlsl", IntPtr.Zero, IntPtr.Zero, entry, "cs_5_0", 1u << 15, 0, out code, out err);
            if (hr != 0)
            {
                string msg = err != null ? Marshal.PtrToStringAnsi(err.GetBufferPointer()) : ("HR=0x" + hr.ToString("X"));
                throw new Exception("HLSL compile failed (" + entry + "): " + msg);
            }
            IntPtr cs;
            hr = Vt<FnCreateCS>(dev, 18)(dev, code.GetBufferPointer(), code.GetBufferSize(), IntPtr.Zero, out cs);
            Marshal.ReleaseComObject(code);
            if (err != null) Marshal.ReleaseComObject(err);
            if (hr != 0) throw new Exception("CreateComputeShader HR=0x" + hr.ToString("X"));
            return cs;
        }
        public static D3D11_MAPPED_SUBRESOURCE Map(IntPtr ctx, IntPtr res, uint mapType)
        { D3D11_MAPPED_SUBRESOURCE m; int hr = Vt<FnMap>(ctx, 14)(ctx, res, 0, mapType, 0, out m); if (hr != 0) throw new Exception("Map HR=0x" + hr.ToString("X")); return m; }
        public static void Unmap(IntPtr ctx, IntPtr res) { Vt<FnUnmap>(ctx, 15)(ctx, res, 0); }
        public static void Dispatch(IntPtr ctx, uint x, uint y, uint z) { Vt<FnDispatch>(ctx, 41)(ctx, x, y, z); }
        public static void CopySubReg(IntPtr ctx, IntPtr dst, uint dx, uint dy, IntPtr src, D3D11_BOX box) { Vt<FnCopySubReg>(ctx, 46)(ctx, dst, 0, dx, dy, 0, src, 0, ref box); }
        public static void CopyRes(IntPtr ctx, IntPtr dst, IntPtr src) { Vt<FnCopyRes>(ctx, 47)(ctx, dst, src); }
        public static void UpdateSub(IntPtr ctx, IntPtr dst, IntPtr box, IntPtr data, uint rowPitch) { Vt<FnUpdateSub>(ctx, 48)(ctx, dst, 0, box, data, rowPitch, 0); }
        public static void CSSetSRV(IntPtr ctx, IntPtr srv) { Vt<FnCSSetSRV>(ctx, 67)(ctx, 0, 1, new[] { srv }); }
        public static void CSSetUAV(IntPtr ctx, IntPtr uav) { Vt<FnCSSetUAV>(ctx, 68)(ctx, 0, 1, new[] { uav }, IntPtr.Zero); }
        public static void CSSetShader(IntPtr ctx, IntPtr cs) { Vt<FnCSSetShader>(ctx, 69)(ctx, cs, IntPtr.Zero, 0); }
        public static void CSSetCB(IntPtr ctx, IntPtr cb) { Vt<FnCSSetCB>(ctx, 71)(ctx, 0, 1, new[] { cb }); }
        public static void Flush(IntPtr ctx) { Vt<FnFlush>(ctx, 111)(ctx); }
    }
    #endregion

    class GpuBrushBench
    {
        const int W = 1080, H = 1790;
        const int STAMPS = 128;

        // Clean-room HLSL Compute Shaders (premultiplied RGBA32F alpha-aware localized Gaussian blur + direct 2D blur)
        const string HLSL = @"
cbuffer StampParams : register(b0) {
    int originX; int originY; int boxW; int boxH;
    float centerX; float centerY; float radius; float sigma;
    float strength; int canvasW; int canvasH; int kernelHalf;
};
Texture2D<float4> gSrc : register(t0);
RWTexture2D<float4> gDst : register(u0);

[numthreads(16, 16, 1)]
void CS_BlurH(uint3 dtid : SV_DispatchThreadID) {
    if ((int)dtid.x >= boxW || (int)dtid.y >= boxH) return;
    int px = originX + (int)dtid.x;
    int py = originY + (int)dtid.y;
    if (px < 0 || py < 0 || px >= canvasW || py >= canvasH) return;
    float inv2s2 = 0.5f / (sigma * sigma);
    float4 acc = float4(0, 0, 0, 0);
    float wsum = 0.0f;
    for (int k = -kernelHalf; k <= kernelHalf; k++) {
        int sx = clamp(px + k, 0, canvasW - 1);
        float w = exp(-(float)(k * k) * inv2s2);
        acc += gSrc[int2(sx, py)] * w;
        wsum += w;
    }
    gDst[int2(px, py)] = acc / wsum;
}

[numthreads(16, 16, 1)]
void CS_BlurV_MaskBlend(uint3 dtid : SV_DispatchThreadID) {
    if ((int)dtid.x >= boxW || (int)dtid.y >= boxH) return;
    int px = originX + (int)dtid.x;
    int py = originY + (int)dtid.y;
    if (px < 0 || py < 0 || px >= canvasW || py >= canvasH) return;
    float dx = (float)px - centerX;
    float dy = (float)py - centerY;
    float dist = sqrt(dx * dx + dy * dy);
    if (dist >= radius) return;
    float mask = 1.0f - (dist / radius);
    mask = mask * mask * (3.0f - 2.0f * mask) * strength; // smoothstep circular brush tip
    float inv2s2 = 0.5f / (sigma * sigma);
    float4 acc = float4(0, 0, 0, 0);
    float wsum = 0.0f;
    for (int k = -kernelHalf; k <= kernelHalf; k++) {
        int sy = clamp(py + k, 0, canvasH - 1);
        float w = exp(-(float)(k * k) * inv2s2);
        acc += gSrc[int2(px, sy)] * w;
        wsum += w;
    }
    float4 blurred = acc / wsum;
    float4 orig = gDst[int2(px, py)];
    gDst[int2(px, py)] = lerp(orig, blurred, mask);
}

[numthreads(16, 16, 1)]
void CS_Blur2D_Direct(uint3 dtid : SV_DispatchThreadID) {
    if ((int)dtid.x >= boxW || (int)dtid.y >= boxH) return;
    int px = originX + (int)dtid.x;
    int py = originY + (int)dtid.y;
    if (px < 0 || py < 0 || px >= canvasW || py >= canvasH) return;
    float dx = (float)px - centerX;
    float dy = (float)py - centerY;
    float dist = sqrt(dx * dx + dy * dy);
    if (dist >= radius) return;
    float mask = 1.0f - (dist / radius);
    mask = mask * mask * (3.0f - 2.0f * mask) * strength;
    float inv2s2 = 0.5f / (sigma * sigma);
    float4 acc = float4(0, 0, 0, 0);
    float wsum = 0.0f;
    for (int ky = -kernelHalf; ky <= kernelHalf; ky++) {
        int sy = clamp(py + ky, 0, canvasH - 1);
        for (int kx = -kernelHalf; kx <= kernelHalf; kx++) {
            int sx = clamp(px + kx, 0, canvasW - 1);
            float w = exp(-(float)(kx * kx + ky * ky) * inv2s2);
            acc += gSrc[int2(sx, sy)] * w;
            wsum += w;
        }
    }
    float4 blurred = acc / wsum;
    float4 orig = gDst[int2(px, py)];
    gDst[int2(px, py)] = lerp(orig, blurred, mask);
}
";

        // Build deterministic 1080x1790 premultiplied RGBA32F canvas (Painted 5-bar OR Transparent-Edge Alpha test)
        static float[] MakeCanvas(bool transparentMode)
        {
            float[] buf = new float[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                bool inBar = (y >= 400 && y < 480) || (y >= 560 && y < 640) || (y >= 720 && y < 800) || (y >= 880 && y < 960) || (y >= 1040 && y < 1120);
                for (int x = 0; x < W; x++)
                {
                    int idx = (y * W + x) * 4;
                    bool inBarX = (x >= 240 && x < 840);
                    if (inBar && inBarX)
                    {
                        // Painted dark crimson/teal striped bar (premultiplied RGBA)
                        float a = 1.0f;
                        buf[idx + 0] = 0.15f * a;
                        buf[idx + 1] = ((x / 32) % 2 == 0 ? 0.55f : 0.10f) * a;
                        buf[idx + 2] = 0.70f * a;
                        buf[idx + 3] = a;
                    }
                    else if (transparentMode)
                    {
                        // Fully transparent pixel (premultiplied 0,0,0,0 — tests alpha-aware fringe safety!)
                        buf[idx + 0] = 0; buf[idx + 1] = 0; buf[idx + 2] = 0; buf[idx + 3] = 0;
                    }
                    else
                    {
                        // Opaque light neutral painted background
                        buf[idx + 0] = 0.88f; buf[idx + 1] = 0.88f; buf[idx + 2] = 0.88f; buf[idx + 3] = 1.0f;
                    }
                }
            }
            return buf;
        }

        static Tuple<float, float>[] MakeLissajousPath(int count)
        {
            var pts = new Tuple<float, float>[count];
            for (int i = 0; i < count; i++)
            {
                double t = 4.0 * i / (double)count;
                float cx = 540.0f + (float)(220.0 * Math.Sin(2.0 * Math.PI * 1.5 * t));
                float cy = 760.0f + (float)(240.0 * Math.Sin(2.0 * Math.PI * 2.25 * t));
                pts[i] = Tuple.Create(cx, cy);
            }
            return pts;
        }

        static float[] MakeGauss1D(int half, float sigma)
        {
            float[] k = new float[2 * half + 1];
            float inv2s2 = 0.5f / (sigma * sigma);
            float sum = 0;
            for (int i = -half; i <= half; i++) { float w = (float)Math.Exp(-(i * i) * inv2s2); k[i + half] = w; sum += w; }
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            return k;
        }

        // Clean-room CPU Separable Alpha-Aware Localized Gaussian Blur (1T or 16T)
        static void RunCpuSeparableStroke(float[] canvas, float[] tmp, Tuple<float, float>[] path, int diameter, bool parallel)
        {
            float radius = diameter * 0.5f;
            float sigma = Math.Max(1.0f, diameter / 6.0f);
            int kh = Math.Min(48, (int)Math.Ceiling(sigma * 2.5f));
            float[] kern = MakeGauss1D(kh, sigma);
            const float strength = 0.75f;

            foreach (var pt in path)
            {
                float cx = pt.Item1, cy = pt.Item2;
                int x0 = Math.Max(0, (int)Math.Floor(cx - radius));
                int x1 = Math.Min(W - 1, (int)Math.Ceiling(cx + radius));
                int y0 = Math.Max(0, (int)Math.Floor(cy - radius));
                int y1 = Math.Min(H - 1, (int)Math.Ceiling(cy + radius));
                int hy0 = Math.Max(0, y0 - kh), hy1 = Math.Min(H - 1, y1 + kh);

                Action<int> passH = (int y) =>
                {
                    int row = y * W;
                    for (int x = x0; x <= x1; x++)
                    {
                        float r = 0, g = 0, b = 0, a = 0;
                        for (int k = -kh; k <= kh; k++)
                        {
                            int sx = x + k; if (sx < 0) sx = 0; else if (sx >= W) sx = W - 1;
                            float w = kern[k + kh];
                            int si = (row + sx) * 4;
                            r += canvas[si] * w; g += canvas[si + 1] * w; b += canvas[si + 2] * w; a += canvas[si + 3] * w;
                        }
                        int di = (row + x) * 4;
                        tmp[di] = r; tmp[di + 1] = g; tmp[di + 2] = b; tmp[di + 3] = a;
                    }
                };
                if (parallel) Parallel.For(hy0, hy1 + 1, passH);
                else for (int y = hy0; y <= hy1; y++) passH(y);

                Action<int> passV = (int y) =>
                {
                    int row = y * W;
                    float dy = y - cy;
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x - cx;
                        float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (dist >= radius) continue;
                        float m = 1.0f - (dist / radius);
                        m = m * m * (3.0f - 2.0f * m) * strength;
                        float r = 0, g = 0, b = 0, a = 0;
                        for (int k = -kh; k <= kh; k++)
                        {
                            int sy = y + k; if (sy < 0) sy = 0; else if (sy >= H) sy = H - 1;
                            float w = kern[k + kh];
                            int si = (sy * W + x) * 4;
                            r += tmp[si] * w; g += tmp[si + 1] * w; b += tmp[si + 2] * w; a += tmp[si + 3] * w;
                        }
                        int di = (row + x) * 4;
                        float om = 1.0f - m;
                        canvas[di + 0] = canvas[di + 0] * om + r * m;
                        canvas[di + 1] = canvas[di + 1] * om + g * m;
                        canvas[di + 2] = canvas[di + 2] * om + b * m;
                        canvas[di + 3] = canvas[di + 3] * om + a * m;
                    }
                };
                if (parallel) Parallel.For(y0, y1 + 1, passV);
                else for (int y = y0; y <= y1; y++) passV(y);
            }
        }

        // Clean-room CPU Direct 2D Non-Separable Blur (for 25px comparison)
        static void RunCpuDirect2DStroke(float[] canvas, float[] snap, Tuple<float, float>[] path, int diameter, bool parallel)
        {
            float radius = diameter * 0.5f;
            float sigma = Math.Max(1.0f, diameter / 6.0f);
            int kh = Math.Min(48, (int)Math.Ceiling(sigma * 2.5f));
            float inv2s2 = 0.5f / (sigma * sigma);
            int kw = 2 * kh + 1;
            float[] k2d = new float[kw * kw];
            float ksum = 0;
            for (int ky = -kh; ky <= kh; ky++)
                for (int kx = -kh; kx <= kh; kx++)
                { float w = (float)Math.Exp(-(kx * kx + ky * ky) * inv2s2); k2d[(ky + kh) * kw + (kx + kh)] = w; ksum += w; }
            for (int i = 0; i < k2d.Length; i++) k2d[i] /= ksum;
            const float strength = 0.75f;

            foreach (var pt in path)
            {
                float cx = pt.Item1, cy = pt.Item2;
                int x0 = Math.Max(0, (int)Math.Floor(cx - radius)), x1 = Math.Min(W - 1, (int)Math.Ceiling(cx + radius));
                int y0 = Math.Max(0, (int)Math.Floor(cy - radius)), y1 = Math.Min(H - 1, (int)Math.Ceiling(cy + radius));
                int sy0 = Math.Max(0, y0 - kh), sy1 = Math.Min(H - 1, y1 + kh);
                int sx0 = Math.Max(0, x0 - kh), sx1 = Math.Min(W - 1, x1 + kh);
                for (int y = sy0; y <= sy1; y++) Buffer.BlockCopy(canvas, (y * W + sx0) * 16, snap, (y * W + sx0) * 16, (sx1 - sx0 + 1) * 16);

                Action<int> rowFn = (int y) =>
                {
                    float dy = y - cy;
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x - cx; float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (dist >= radius) continue;
                        float m = 1.0f - (dist / radius); m = m * m * (3.0f - 2.0f * m) * strength;
                        float r = 0, g = 0, b = 0, a = 0;
                        for (int ky = -kh; ky <= kh; ky++)
                        {
                            int sy = y + ky; if (sy < 0) sy = 0; else if (sy >= H) sy = H - 1;
                            int krow = (ky + kh) * kw; int srow = sy * W;
                            for (int kx = -kh; kx <= kh; kx++)
                            {
                                int sx = x + kx; if (sx < 0) sx = 0; else if (sx >= W) sx = W - 1;
                                float w = k2d[krow + (kx + kh)]; int si = (srow + sx) * 4;
                                r += snap[si] * w; g += snap[si + 1] * w; b += snap[si + 2] * w; a += snap[si + 3] * w;
                            }
                        }
                        int di = (y * W + x) * 4; float om = 1.0f - m;
                        canvas[di] = canvas[di] * om + r * m; canvas[di + 1] = canvas[di + 1] * om + g * m;
                        canvas[di + 2] = canvas[di + 2] * om + b * m; canvas[di + 3] = canvas[di + 3] * om + a * m;
                    }
                };
                if (parallel) Parallel.For(y0, y1 + 1, rowFn); else for (int y = y0; y <= y1; y++) rowFn(y);
            }
        }

        static double[] CompareBuffers(float[] a, float[] b)
        {
            double maxErr = 0, sumAbs = 0, sumSq = 0;
            double maxAlphaErr = 0;
            long n = a.Length;
            for (long i = 0; i < n; i++)
            {
                double d = Math.Abs(a[i] - b[i]);
                if (d > maxErr) maxErr = d;
                if ((i & 3) == 3 && d > maxAlphaErr) maxAlphaErr = d;
                sumAbs += d; sumSq += d * d;
            }
            double mad = sumAbs / n;
            double rmse = Math.Sqrt(sumSq / n);
            double psnr = rmse > 1e-12 ? (20.0 * Math.Log10(1.0 / rmse)) : 99.99;
            return new[] { maxErr, mad, rmse, psnr, maxAlphaErr };
        }

        static int Main(string[] args)
        {
            bool sustainedMode = args.Length >= 1 && args[0] == "--sustained";
            string outCsv = (!sustainedMode && args.Length >= 1) ? args[0] : "CPU_GPU_COMPARISON.csv";
            if (!sustainedMode) Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outCsv)));

            // Bind hardware Adapter[0] (AMD Radeon(TM) Graphics)
            Guid gFact = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IDXGIFactory1 factory;
            if (D3D11Native.CreateDXGIFactory1(ref gFact, out factory) != 0) throw new Exception("CreateDXGIFactory1 failed");
            IDXGIAdapter1 adapter;
            if (factory.EnumAdapters1(0, out adapter) != 0) throw new Exception("No GPU adapter 0");
            DXGI_ADAPTER_DESC1 adesc; adapter.GetDesc1(out adesc);
            Console.WriteLine("GPU Target: {0} (LUID=0x{1:X16} Dedicated={2:F0}MB Shared={3:F0}MB)",
                adesc.Description, (ulong)adesc.AdapterLuid, adesc.DedicatedVideoMemory.ToUInt64() / 1048576.0, adesc.SharedSystemMemory.ToUInt64() / 1048576.0);
            IDXGIAdapter1 adapter1;
            if (factory.EnumAdapters1(1, out adapter1) == 0)
            {
                DXGI_ADAPTER_DESC1 a1desc; adapter1.GetDesc1(out a1desc);
                Console.WriteLine("GPU Adapter[1]: {0} (LUID=0x{1:X16} Software={2})", a1desc.Description, (ulong)a1desc.AdapterLuid, (a1desc.Flags & 2) != 0);
                Marshal.ReleaseComObject(adapter1);
            }

            IntPtr adPtr = Marshal.GetIUnknownForObject(adapter);
            int[] fls = { 0xc100, 0xc000, 0xb100, 0xb000 };
            IntPtr dev, ctx; int chosenFL;
            int hr = D3D11Native.D3D11CreateDevice(adPtr, 0, IntPtr.Zero, 0, fls, (uint)fls.Length, 7, out dev, out chosenFL, out ctx);
            Marshal.Release(adPtr); Marshal.ReleaseComObject(adapter); Marshal.ReleaseComObject(factory);
            if (hr != 0) throw new Exception("D3D11CreateDevice HR=0x" + hr.ToString("X"));

            // Compile Compute Shaders
            IntPtr csH = D3D11Native.CreateCS(dev, HLSL, "CS_BlurH");
            IntPtr csV = D3D11Native.CreateCS(dev, HLSL, "CS_BlurV_MaskBlend");
            IntPtr cs2D = D3D11Native.CreateCS(dev, HLSL, "CS_Blur2D_Direct");

            // Allocate GPU Textures (1080x1790 DXGI_FORMAT_R32G32B32A32_FLOAT = 2)
            // texCanvas (SRV+UAV), texTemp (SRV+UAV), texStageRead (STAGING READ), texStageWrite (STAGING WRITE)
            var tDesc = new D3D11_TEXTURE2D_DESC { Width = W, Height = H, MipLevels = 1, ArraySize = 1, Format = 2, SampleCount = 1, SampleQuality = 0, Usage = 0, BindFlags = 0x8 | 0x80 };
            IntPtr texCanvas = D3D11Native.CreateTex2D(dev, tDesc, IntPtr.Zero);
            IntPtr texTemp   = D3D11Native.CreateTex2D(dev, tDesc, IntPtr.Zero);
            IntPtr srvCanvas = D3D11Native.CreateSRV(dev, texCanvas);
            IntPtr uavCanvas = D3D11Native.CreateUAV(dev, texCanvas);
            IntPtr srvTemp   = D3D11Native.CreateSRV(dev, texTemp);
            IntPtr uavTemp   = D3D11Native.CreateUAV(dev, texTemp);

            var stReadDesc = new D3D11_TEXTURE2D_DESC { Width = W, Height = H, MipLevels = 1, ArraySize = 1, Format = 2, SampleCount = 1, SampleQuality = 0, Usage = 3, BindFlags = 0, CPUAccessFlags = 0x20000 };
            IntPtr texStageRead = D3D11Native.CreateTex2D(dev, stReadDesc, IntPtr.Zero);

            var cbDesc = new D3D11_BUFFER_DESC { ByteWidth = 48, Usage = 0, BindFlags = 4 };
            IntPtr cbStamp = D3D11Native.CreateBuffer(dev, cbDesc, IntPtr.Zero);

            Action<float[]> uploadFullCanvas = (float[] src) =>
            {
                GCHandle pin = GCHandle.Alloc(src, GCHandleType.Pinned);
                try { D3D11Native.UpdateSub(ctx, texCanvas, IntPtr.Zero, pin.AddrOfPinnedObject(), (uint)(W * 16)); }
                finally { pin.Free(); }
            };
            Action<float[]> readbackFullCanvas = (float[] dst) =>
            {
                D3D11Native.CopyRes(ctx, texStageRead, texCanvas);
                var mapped = D3D11Native.Map(ctx, texStageRead, 1); // D3D11_MAP_READ
                try
                {
                    for (int y = 0; y < H; y++)
                        Marshal.Copy(IntPtr.Add(mapped.pData, (int)(y * mapped.RowPitch)), dst, y * W * 4, W * 4);
                }
                finally { D3D11Native.Unmap(ctx, texStageRead); }
            };

            // Warmup all 3 GPU compute shaders once so first measurement excludes driver PSO/JIT!
            float[] warm = MakeCanvas(false);
            uploadFullCanvas(warm);
            IntPtr cbWarmMem = Marshal.AllocHGlobal(48);
            var cbWarm = new StampCB { OriginX = 100, OriginY = 100, BoxW = 32, BoxH = 32, CenterX = 116, CenterY = 116, Radius = 12.5f, Sigma = 4.16f, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = 11 };
            Marshal.StructureToPtr(cbWarm, cbWarmMem, false);
            D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbWarmMem, 48);
            Marshal.FreeHGlobal(cbWarmMem);
            D3D11Native.CSSetCB(ctx, cbStamp);
            D3D11Native.CSSetShader(ctx, csH); D3D11Native.CSSetSRV(ctx, srvCanvas); D3D11Native.CSSetUAV(ctx, uavTemp); D3D11Native.Dispatch(ctx, 2, 2, 1);
            D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
            D3D11Native.CSSetShader(ctx, csV); D3D11Native.CSSetSRV(ctx, srvTemp); D3D11Native.CSSetUAV(ctx, uavCanvas); D3D11Native.Dispatch(ctx, 2, 2, 1);
            D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
            D3D11Native.CSSetShader(ctx, cs2D); D3D11Native.CSSetSRV(ctx, srvTemp); D3D11Native.CSSetUAV(ctx, uavCanvas); D3D11Native.Dispatch(ctx, 2, 2, 1);
            D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
            D3D11Native.Flush(ctx);
            readbackFullCanvas(warm);

            var path = MakeLissajousPath(STAMPS);
            var proc = Process.GetCurrentProcess();
            var layers = new[] { Tuple.Create("Painted", false), Tuple.Create("TransparentEdge", true) };
            var configs = new[]
            {
                Tuple.Create("SeparableGaussian", 25),
                Tuple.Create("SeparableGaussian", 64),
                Tuple.Create("SeparableGaussian", 150),
                Tuple.Create("SeparableGaussian", 250),
                Tuple.Create("Direct2DGaussian",  25)
            };

            // Reusable CPU scratch buffers
            float[] cpuTmp = new float[W * H * 4];
            float[] gpuOut = new float[W * H * 4];
            IntPtr cbMem = Marshal.AllocHGlobal(48);

            if (sustainedMode)
            {
                int sDiam = args.Length >= 2 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 150;
                double sSec = args.Length >= 3 ? double.Parse(args[2], CultureInfo.InvariantCulture) : 6.0;
                float sRad = sDiam * 0.5f;
                float sSig = Math.Max(1.0f, sDiam / 6.0f);
                int sKh = Math.Min(48, (int)Math.Ceiling(sSig * 2.5f));
                float[] sCanvas = MakeCanvas(false);
                uploadFullCanvas(sCanvas);
                D3D11Native.Flush(ctx);
                proc.Refresh(); double cStart = proc.TotalProcessorTime.TotalMilliseconds;
                Stopwatch swSus = Stopwatch.StartNew();
                long totalStamps = 0;
                var b1 = new D3D11_BOX { left = 0, top = 0, front = 0, right = 1, bottom = 1, back = 1 };
                while (swSus.Elapsed.TotalSeconds < sSec)
                {
                    foreach (var pt in path)
                    {
                        float cx = pt.Item1, cy = pt.Item2;
                        int x0 = Math.Max(0, (int)Math.Floor(cx - sRad)), x1 = Math.Min(W - 1, (int)Math.Ceiling(cx + sRad));
                        int y0 = Math.Max(0, (int)Math.Floor(cy - sRad)), y1 = Math.Min(H - 1, (int)Math.Ceiling(cy + sRad));
                        int hy0 = Math.Max(0, y0 - sKh), hy1 = Math.Min(H - 1, y1 + sKh);
                        int bw = x1 - x0 + 1;
                        var cbH = new StampCB { OriginX = x0, OriginY = hy0, BoxW = bw, BoxH = hy1 - hy0 + 1, CenterX = cx, CenterY = cy, Radius = sRad, Sigma = sSig, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = sKh };
                        Marshal.StructureToPtr(cbH, cbMem, false);
                        D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                        D3D11Native.CSSetShader(ctx, csH); D3D11Native.CSSetCB(ctx, cbStamp); D3D11Native.CSSetSRV(ctx, srvCanvas); D3D11Native.CSSetUAV(ctx, uavTemp);
                        D3D11Native.Dispatch(ctx, (uint)((cbH.BoxW + 15) / 16), (uint)((cbH.BoxH + 15) / 16), 1);
                        D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
                        var cbV = new StampCB { OriginX = x0, OriginY = y0, BoxW = bw, BoxH = y1 - y0 + 1, CenterX = cx, CenterY = cy, Radius = sRad, Sigma = sSig, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = sKh };
                        Marshal.StructureToPtr(cbV, cbMem, false);
                        D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                        D3D11Native.CSSetShader(ctx, csV); D3D11Native.CSSetCB(ctx, cbStamp); D3D11Native.CSSetSRV(ctx, srvTemp); D3D11Native.CSSetUAV(ctx, uavCanvas);
                        D3D11Native.Dispatch(ctx, (uint)((cbV.BoxW + 15) / 16), (uint)((cbV.BoxH + 15) / 16), 1);
                        D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
                        totalStamps++;
                    }
                    D3D11Native.CopySubReg(ctx, texStageRead, 0, 0, texCanvas, b1);
                    D3D11Native.Map(ctx, texStageRead, 1); D3D11Native.Unmap(ctx, texStageRead);
                }
                swSus.Stop(); proc.Refresh();
                double susCpu = proc.TotalProcessorTime.TotalMilliseconds - cStart;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "SUSTAINED_GPU,diam={0},wall_ms={1:F1},stamps={2},stamps_per_sec={3:F1},ms_per_stamp={4:F4},proc_cpu_ms={5:F1},cpu_pct_16t={6:F2},ws_mb={7:F1}",
                    sDiam, swSus.Elapsed.TotalMilliseconds, totalStamps, totalStamps / swSus.Elapsed.TotalSeconds,
                    swSus.Elapsed.TotalMilliseconds / totalStamps, susCpu,
                    100.0 * susCpu / (swSus.Elapsed.TotalMilliseconds * 16.0), proc.WorkingSet64 / 1048576.0));
                Marshal.FreeHGlobal(cbMem);
                foreach (var p in new[] { csH, csV, cs2D, srvCanvas, uavCanvas, srvTemp, uavTemp, texCanvas, texTemp, texStageRead, cbStamp, ctx, dev })
                    if (p != IntPtr.Zero) Marshal.Release(p);
                return 0;
            }

            using (var sw = new StreamWriter(outCsv, false, Encoding.UTF8))
            {
                string hdr = "layer,operation,diameter_px,stamps,backend,total_wall_ms,ms_per_stamp,compute_ms,transfer_sync_ms,proc_cpu_ms,cpu_pct_16t,ws_mb,max_abs_err,mad_err,rmse_err,psnr_db,max_alpha_err,speedup_vs_cpu1t,speedup_vs_cpu16t";
                sw.WriteLine(hdr); Console.WriteLine(hdr);

                foreach (var lyr in layers)
                {
                    float[] initCanvas = MakeCanvas(lyr.Item2);
                    foreach (var cfg in configs)
                    {
                        string op = cfg.Item1; int diam = cfg.Item2;
                        float radius = diam * 0.5f;
                        float sigma = Math.Max(1.0f, diam / 6.0f);
                        int kh = Math.Min(48, (int)Math.Ceiling(sigma * 2.5f));
                        bool isDirect = (op == "Direct2DGaussian");

                        // 1. CPU_1T Golden Reference
                        float[] refCanvas = (float[])initCanvas.Clone();
                        proc.Refresh(); double c0 = proc.TotalProcessorTime.TotalMilliseconds;
                        Stopwatch t1 = Stopwatch.StartNew();
                        if (isDirect) RunCpuDirect2DStroke(refCanvas, cpuTmp, path, diam, false);
                        else RunCpuSeparableStroke(refCanvas, cpuTmp, path, diam, false);
                        t1.Stop(); proc.Refresh();
                        double cpu1Wall = t1.Elapsed.TotalMilliseconds;
                        double cpu1Cpu = proc.TotalProcessorTime.TotalMilliseconds - c0;
                        double ws1 = proc.WorkingSet64 / 1048576.0;
                        string r1 = string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},CPU_1T,{4:F2},{5:F3},{4:F2},0.00,{6:F1},{7:F2},{8:F1},0.000000,0.000000,0.000000,99.99,0.000000,1.00,0.00",
                            lyr.Item1, op, diam, STAMPS, cpu1Wall, cpu1Wall / STAMPS, cpu1Cpu, 100.0 * cpu1Cpu / (Math.Max(1, cpu1Wall) * 16.0), ws1);
                        sw.WriteLine(r1); Console.WriteLine(r1);

                        // 2. CPU_16T Event-Driven Multi-Threaded
                        float[] mtCanvas = (float[])initCanvas.Clone();
                        proc.Refresh(); c0 = proc.TotalProcessorTime.TotalMilliseconds;
                        Stopwatch t16 = Stopwatch.StartNew();
                        if (isDirect) RunCpuDirect2DStroke(mtCanvas, cpuTmp, path, diam, true);
                        else RunCpuSeparableStroke(mtCanvas, cpuTmp, path, diam, true);
                        t16.Stop(); proc.Refresh();
                        double cpu16Wall = t16.Elapsed.TotalMilliseconds;
                        double cpu16Cpu = proc.TotalProcessorTime.TotalMilliseconds - c0;
                        var e16 = CompareBuffers(refCanvas, mtCanvas);
                        string r16 = string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},CPU_16T,{4:F2},{5:F3},{4:F2},0.00,{6:F1},{7:F2},{8:F1},{9:F6},{10:F6},{11:F6},{12:F2},{13:F6},{14:F2},1.00",
                            lyr.Item1, op, diam, STAMPS, cpu16Wall, cpu16Wall / STAMPS, cpu16Cpu, 100.0 * cpu16Cpu / (Math.Max(1, cpu16Wall) * 16.0), proc.WorkingSet64 / 1048576.0,
                            e16[0], e16[1], e16[2], e16[3], e16[4], cpu1Wall / Math.Max(0.01, cpu16Wall));
                        sw.WriteLine(r16); Console.WriteLine(r16);

                        // 3. GPU_RESIDENT (persistent VRAM canvas + tiny 48-byte CB per stamp + single final sync/readback)
                        uploadFullCanvas(initCanvas);
                        D3D11Native.Flush(ctx);
                        proc.Refresh(); c0 = proc.TotalProcessorTime.TotalMilliseconds;
                        Stopwatch tgAll = Stopwatch.StartNew();
                        Stopwatch tgComp = Stopwatch.StartNew();
                        foreach (var pt in path)
                        {
                            float cx = pt.Item1, cy = pt.Item2;
                            int x0 = Math.Max(0, (int)Math.Floor(cx - radius)), x1 = Math.Min(W - 1, (int)Math.Ceiling(cx + radius));
                            int y0 = Math.Max(0, (int)Math.Floor(cy - radius)), y1 = Math.Min(H - 1, (int)Math.Ceiling(cy + radius));
                            int hy0 = Math.Max(0, y0 - kh), hy1 = Math.Min(H - 1, y1 + kh);
                            int bw = x1 - x0 + 1;

                            if (isDirect)
                            {
                                var bx = new D3D11_BOX { left = (uint)Math.Max(0, x0 - kh), top = (uint)hy0, front = 0, right = (uint)Math.Min(W, x1 + kh + 1), bottom = (uint)(hy1 + 1), back = 1 };
                                D3D11Native.CopySubReg(ctx, texTemp, bx.left, bx.top, texCanvas, bx);
                                var cb = new StampCB { OriginX = x0, OriginY = y0, BoxW = bw, BoxH = y1 - y0 + 1, CenterX = cx, CenterY = cy, Radius = radius, Sigma = sigma, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = kh };
                                Marshal.StructureToPtr(cb, cbMem, false);
                                D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                                D3D11Native.CSSetShader(ctx, cs2D);
                                D3D11Native.CSSetCB(ctx, cbStamp);
                                D3D11Native.CSSetSRV(ctx, srvTemp);
                                D3D11Native.CSSetUAV(ctx, uavCanvas);
                                D3D11Native.Dispatch(ctx, (uint)((cb.BoxW + 15) / 16), (uint)((cb.BoxH + 15) / 16), 1);
                                D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
                            }
                            else
                            {
                                // Pass H: texCanvas (SRV) -> texTemp (UAV) across extended Y strip [hy0..hy1]
                                var cbH = new StampCB { OriginX = x0, OriginY = hy0, BoxW = bw, BoxH = hy1 - hy0 + 1, CenterX = cx, CenterY = cy, Radius = radius, Sigma = sigma, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = kh };
                                Marshal.StructureToPtr(cbH, cbMem, false);
                                D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                                D3D11Native.CSSetShader(ctx, csH);
                                D3D11Native.CSSetCB(ctx, cbStamp);
                                D3D11Native.CSSetSRV(ctx, srvCanvas);
                                D3D11Native.CSSetUAV(ctx, uavTemp);
                                D3D11Native.Dispatch(ctx, (uint)((cbH.BoxW + 15) / 16), (uint)((cbH.BoxH + 15) / 16), 1);
                                D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);

                                // Pass V + Mask Blend: texTemp (SRV) -> texCanvas (UAV) across [y0..y1]
                                var cbV = new StampCB { OriginX = x0, OriginY = y0, BoxW = bw, BoxH = y1 - y0 + 1, CenterX = cx, CenterY = cy, Radius = radius, Sigma = sigma, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = kh };
                                Marshal.StructureToPtr(cbV, cbMem, false);
                                D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                                D3D11Native.CSSetShader(ctx, csV);
                                D3D11Native.CSSetCB(ctx, cbStamp);
                                D3D11Native.CSSetSRV(ctx, srvTemp);
                                D3D11Native.CSSetUAV(ctx, uavCanvas);
                                D3D11Native.Dispatch(ctx, (uint)((cbV.BoxW + 15) / 16), (uint)((cbV.BoxH + 15) / 16), 1);
                                D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
                            }
                        }
                        // Force GPU completion barrier via tiny 1x1 staging copy so compute_ms is true GPU completion!
                        var b1 = new D3D11_BOX { left = 0, top = 0, front = 0, right = 1, bottom = 1, back = 1 };
                        D3D11Native.CopySubReg(ctx, texStageRead, 0, 0, texCanvas, b1);
                        D3D11Native.Map(ctx, texStageRead, 1); D3D11Native.Unmap(ctx, texStageRead);
                        tgComp.Stop();

                        Stopwatch tgXfer = Stopwatch.StartNew();
                        readbackFullCanvas(gpuOut);
                        tgXfer.Stop();
                        tgAll.Stop();
                        proc.Refresh();
                        double grCpu = proc.TotalProcessorTime.TotalMilliseconds - c0;
                        var eGR = CompareBuffers(refCanvas, gpuOut);
                        string rGR = string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},GPU_RESIDENT,{4:F2},{5:F3},{6:F2},{7:F2},{8:F1},{9:F2},{10:F1},{11:F6},{12:F6},{13:F6},{14:F2},{15:F6},{16:F2},{17:F2}",
                            lyr.Item1, op, diam, STAMPS, tgAll.Elapsed.TotalMilliseconds, tgComp.Elapsed.TotalMilliseconds / STAMPS,
                            tgComp.Elapsed.TotalMilliseconds, tgXfer.Elapsed.TotalMilliseconds, grCpu,
                            100.0 * grCpu / (Math.Max(1, tgAll.Elapsed.TotalMilliseconds) * 16.0), proc.WorkingSet64 / 1048576.0,
                            eGR[0], eGR[1], eGR[2], eGR[3], eGR[4],
                            cpu1Wall / Math.Max(0.01, tgComp.Elapsed.TotalMilliseconds),
                            cpu16Wall / Math.Max(0.01, tgComp.Elapsed.TotalMilliseconds));
                        sw.WriteLine(rGR); Console.WriteLine(rGR);

                        // 4. GPU_ROUNDTRIP (naive hybrid: upload dirty rect + CS dispatch + sync readback dirty rect EVERY stamp!)
                        float[] rtCanvas = (float[])initCanvas.Clone();
                        uploadFullCanvas(rtCanvas);
                        proc.Refresh(); c0 = proc.TotalProcessorTime.TotalMilliseconds;
                        Stopwatch trtAll = Stopwatch.StartNew();
                        double rtXferMs = 0, rtCompMs = 0;
                        GCHandle rtPin = GCHandle.Alloc(rtCanvas, GCHandleType.Pinned);
                        try
                        {
                            foreach (var pt in path)
                            {
                                float cx = pt.Item1, cy = pt.Item2;
                                int x0 = Math.Max(0, (int)Math.Floor(cx - radius)), x1 = Math.Min(W - 1, (int)Math.Ceiling(cx + radius));
                                int y0 = Math.Max(0, (int)Math.Floor(cy - radius)), y1 = Math.Min(H - 1, (int)Math.Ceiling(cy + radius));
                                int sx0 = Math.Max(0, x0 - kh), sx1 = Math.Min(W - 1, x1 + kh);
                                int sy0 = Math.Max(0, y0 - kh), sy1 = Math.Min(H - 1, y1 + kh);
                                int bw = x1 - x0 + 1;

                                // Upload dirty patch CPU -> GPU
                                Stopwatch swX = Stopwatch.StartNew();
                                var uBox = new D3D11_BOX { left = (uint)sx0, top = (uint)sy0, front = 0, right = (uint)(sx1 + 1), bottom = (uint)(sy1 + 1), back = 1 };
                                IntPtr uBoxPtr = Marshal.AllocHGlobal(24);
                                Marshal.StructureToPtr(uBox, uBoxPtr, false);
                                IntPtr srcOff = IntPtr.Add(rtPin.AddrOfPinnedObject(), (sy0 * W + sx0) * 16);
                                D3D11Native.UpdateSub(ctx, texCanvas, uBoxPtr, srcOff, (uint)(W * 16));
                                Marshal.FreeHGlobal(uBoxPtr);
                                swX.Stop(); rtXferMs += swX.Elapsed.TotalMilliseconds;

                                // Dispatch CS
                                Stopwatch swC = Stopwatch.StartNew();
                                if (isDirect)
                                {
                                    D3D11Native.CopySubReg(ctx, texTemp, (uint)sx0, (uint)sy0, texCanvas, uBox);
                                    var cb = new StampCB { OriginX = x0, OriginY = y0, BoxW = bw, BoxH = y1 - y0 + 1, CenterX = cx, CenterY = cy, Radius = radius, Sigma = sigma, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = kh };
                                    Marshal.StructureToPtr(cb, cbMem, false);
                                    D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                                    D3D11Native.CSSetShader(ctx, cs2D); D3D11Native.CSSetCB(ctx, cbStamp);
                                    D3D11Native.CSSetSRV(ctx, srvTemp); D3D11Native.CSSetUAV(ctx, uavCanvas);
                                    D3D11Native.Dispatch(ctx, (uint)((cb.BoxW + 15) / 16), (uint)((cb.BoxH + 15) / 16), 1);
                                    D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
                                }
                                else
                                {
                                    var cbH = new StampCB { OriginX = x0, OriginY = sy0, BoxW = bw, BoxH = sy1 - sy0 + 1, CenterX = cx, CenterY = cy, Radius = radius, Sigma = sigma, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = kh };
                                    Marshal.StructureToPtr(cbH, cbMem, false);
                                    D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                                    D3D11Native.CSSetShader(ctx, csH); D3D11Native.CSSetCB(ctx, cbStamp);
                                    D3D11Native.CSSetSRV(ctx, srvCanvas); D3D11Native.CSSetUAV(ctx, uavTemp);
                                    D3D11Native.Dispatch(ctx, (uint)((cbH.BoxW + 15) / 16), (uint)((cbH.BoxH + 15) / 16), 1);
                                    D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);

                                    var cbV = new StampCB { OriginX = x0, OriginY = y0, BoxW = bw, BoxH = y1 - y0 + 1, CenterX = cx, CenterY = cy, Radius = radius, Sigma = sigma, Strength = 0.75f, CanvasW = W, CanvasH = H, KernelHalf = kh };
                                    Marshal.StructureToPtr(cbV, cbMem, false);
                                    D3D11Native.UpdateSub(ctx, cbStamp, IntPtr.Zero, cbMem, 48);
                                    D3D11Native.CSSetShader(ctx, csV); D3D11Native.CSSetCB(ctx, cbStamp);
                                    D3D11Native.CSSetSRV(ctx, srvTemp); D3D11Native.CSSetUAV(ctx, uavCanvas);
                                    D3D11Native.Dispatch(ctx, (uint)((cbV.BoxW + 15) / 16), (uint)((cbV.BoxH + 15) / 16), 1);
                                    D3D11Native.CSSetSRV(ctx, IntPtr.Zero); D3D11Native.CSSetUAV(ctx, IntPtr.Zero);
                                }
                                swC.Stop(); rtCompMs += swC.Elapsed.TotalMilliseconds;

                                // Readback dirty patch GPU -> CPU (forces pipeline flush + sync stall!)
                                swX.Restart();
                                var rBox = new D3D11_BOX { left = (uint)x0, top = (uint)y0, front = 0, right = (uint)(x1 + 1), bottom = (uint)(y1 + 1), back = 1 };
                                D3D11Native.CopySubReg(ctx, texStageRead, (uint)x0, (uint)y0, texCanvas, rBox);
                                var mapped = D3D11Native.Map(ctx, texStageRead, 1);
                                try
                                {
                                    int floatsPerRow = bw * 4;
                                    for (int y = y0; y <= y1; y++)
                                        Marshal.Copy(IntPtr.Add(mapped.pData, (int)(y * mapped.RowPitch + x0 * 16)), rtCanvas, (y * W + x0) * 4, floatsPerRow);
                                }
                                finally { D3D11Native.Unmap(ctx, texStageRead); }
                                swX.Stop(); rtXferMs += swX.Elapsed.TotalMilliseconds;
                            }
                        }
                        finally { rtPin.Free(); }
                        trtAll.Stop(); proc.Refresh();
                        double rtCpu = proc.TotalProcessorTime.TotalMilliseconds - c0;
                        var eRT = CompareBuffers(refCanvas, rtCanvas);
                        string rRT = string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},GPU_ROUNDTRIP,{4:F2},{5:F3},{6:F2},{7:F2},{8:F1},{9:F2},{10:F1},{11:F6},{12:F6},{13:F6},{14:F2},{15:F6},{16:F2},{17:F2}",
                            lyr.Item1, op, diam, STAMPS, trtAll.Elapsed.TotalMilliseconds, trtAll.Elapsed.TotalMilliseconds / STAMPS,
                            rtCompMs, rtXferMs, rtCpu,
                            100.0 * rtCpu / (Math.Max(1, trtAll.Elapsed.TotalMilliseconds) * 16.0), proc.WorkingSet64 / 1048576.0,
                            eRT[0], eRT[1], eRT[2], eRT[3], eRT[4],
                            cpu1Wall / Math.Max(0.01, trtAll.Elapsed.TotalMilliseconds),
                            cpu16Wall / Math.Max(0.01, trtAll.Elapsed.TotalMilliseconds));
                        sw.WriteLine(rRT); Console.WriteLine(rRT);
                    }
                }
            }

            Marshal.FreeHGlobal(cbMem);
            foreach (var p in new[] { csH, csV, cs2D, srvCanvas, uavCanvas, srvTemp, uavTemp, texCanvas, texTemp, texStageRead, cbStamp, ctx, dev })
                if (p != IntPtr.Zero) Marshal.Release(p);
            return 0;
        }
    }
}
