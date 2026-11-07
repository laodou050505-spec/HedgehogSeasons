// 四季全局参数（由 SeasonDirector 每帧写入），所有毛毡材质共用。
#ifndef SIJI_SEASON_INCLUDED
#define SIJI_SEASON_INCLUDED

float  _SijiSeasonFrom;     // 0 春 1 夏 2 秋 3 冬
float  _SijiSeasonTo;
float4 _SijiWaveOrigin;     // xyz = 换季波纹原点（刺猬脚下），w = 当前波纹半径
float  _SijiWaveSoft;       // 波纹前沿的宽度
float4 _SijiJar;            // xyz = 玻璃罩中心，w = 半径
float  _SijiJarSeason;
float  _SijiJarOn;
float4 _SijiGrass[4];       // 草地（岛面）四季颜色
float4 _SijiFoliage[4];     // 树叶四季颜色
float4 _SijiSnowColor;

float4 SijiOneHot(float s)
{
    return float4(abs(s - 0) < 0.5, abs(s - 1) < 0.5, abs(s - 2) < 0.5, abs(s - 3) < 0.5);
}

// 某个世界位置此刻的四季权重（波纹扫过的地方已经是新季节；玻璃罩里停在罩住的季节）
float4 SijiSeasonWeights(float3 ws, out float edge)
{
    float d = distance(ws, _SijiWaveOrigin.xyz);
    float k = saturate((_SijiWaveOrigin.w - d) / max(_SijiWaveSoft, 1e-3));
    edge = k * (1 - k) * 4;
    float4 w = lerp(SijiOneHot(_SijiSeasonFrom), SijiOneHot(_SijiSeasonTo), k);
    float jd = distance(ws, _SijiJar.xyz);
    float jar = _SijiJarOn * (1 - smoothstep(_SijiJar.w * 0.88, _SijiJar.w, jd));
    w = lerp(w, SijiOneHot(_SijiJarSeason), jar);
    edge *= 1 - jar;
    return w;
}

// 季节装饰的“长出 / 缩回”进度（0~1，带一点回弹）：每一株按枢轴位置错开先后，不是整片同时冒出来。
//   mask = 这件装饰在春夏秋冬出现的程度；pivotWS = 它自己的枢轴（世界坐标）
float SijiHash31(float3 p) { p = frac(p * 0.1031 * 91.7); p += dot(p, p.yzx + 33.33); return frac((p.x + p.y) * p.z); }
float SijiDecorGrow(float3 pivotWS, float4 mask)
{
    float edge;
    float4 w = SijiSeasonWeights(pivotWS, edge);
    float s = saturate(dot(w, mask));
    float h = SijiHash31(floor(pivotWS * 400));
    float g = saturate((s - h * 0.55) / 0.45);
    float e = g * g * (3 - 2 * g);
    return e + 0.16 * sin(g * 3.14159) * (1 - abs(s * 2 - 1) * 0.3);   // 长到头稍微鼓一下再回落
}

float3 SijiPalette(float4 pal[4], float4 w)
{
    return pal[0].rgb * w.x + pal[1].rgb * w.y + pal[2].rgb * w.z + pal[3].rgb * w.w;
}

#endif
