#ifndef YAM_AMBIANCE
#define YAM_AMBIANCE
// Lumière ambiante du monde, ou celle, neutre, des aperçus de l'interface.
float4 _YamAmbiance;
half3 YamAmbiance(half3 n) { return _YamAmbiance.a > 0.5 ? (half3)_YamAmbiance.rgb : SampleSH(n); }
#endif
