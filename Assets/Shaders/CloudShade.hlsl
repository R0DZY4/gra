// Cienie chmur także w świetle otoczenia (decyzja gracza: cienie chmur mają być widać na mapie).
// Tekstura cieni (light cookie, SkyView) przyciemnia samo słońce. Teren w dużej części rozjaśnia jednak światło
// nieba, więc samo słońce w cieniu to tylko kilka procent różnicy. Pod chmurą słabnie więc też światło otoczenia.
// [propozycja Claude] Światło otoczenia pod chmurą słabnie o połowę tego, o ile słabnie słońce.
#ifndef OSADA_CLOUD_SHADE_INCLUDED
#define OSADA_CLOUD_SHADE_INCLUDED

half OsadaCloudShade(float3 positionWS)
{
#if defined(_LIGHT_COOKIES)
    return SampleMainLightCookie(positionWS).r;
#else
    return 1;
#endif
}

half OsadaAmbientCloudShade(float3 positionWS)
{
    return lerp(1, OsadaCloudShade(positionWS), 0.5);
}

#endif
