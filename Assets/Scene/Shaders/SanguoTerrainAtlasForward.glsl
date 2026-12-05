vec4 TerrainAtlasForward(vec2 controlUV, vec2 localXZ, vec3 worldPos, vec4 vertexColor,
                         vec3 n, vec3 t, vec3 b, vec2 lightmapUV2, vec4 lightmapScaleOffset)
{
    TerrainAtlasSample terrain = SampleTerrainAtlas(controlUV, localXZ, worldPos, _MainTex_SrgbDecode);
    vec3 normal = ResolveTerrainNormal(terrain, n, t, b);
    vec3 baseColor = terrain.albedo.rgb * vertexColor.rgb * _MainColor.rgb;
    float roughness = TerrainRoughness(terrain);
    vec3 view = normalize(_WorldSpaceCameraPos.xyz - worldPos);
    vec3 irradiance = CalculateGI(worldPos, normal, lightmapUV2, controlUV, lightmapScaleOffset);
    vec3 f0 = vec3(0.04);
    vec3 fresnel = FresnelSchlickRoughness(max(dot(normal, view), 0.0), f0, roughness);
    vec3 specular = MixIndirectSpecular(irradiance * fresnel * mix(1.0 - roughness * roughness, 1.0, 0.25),
        worldPos, normal, view, f0, roughness);
    vec3 lighting = CalculateForwardLighting(worldPos, normal, view, baseColor, 0.0, roughness, 1.0);
    return vec4(ApplyFog(irradiance * baseColor + specular + lighting, worldPos), 1.0);
}
