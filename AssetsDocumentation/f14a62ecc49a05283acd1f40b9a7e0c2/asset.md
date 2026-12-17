---
name: Fog_Card
---
Unlit, transparent, two-sided. Scrolls a noise texture and fades the card's edges.

```hlsl
c.a *= tex2D(_MainTex, i.uv).r * _Density;
```

| Property | Purpose |
| --- | --- |
| `_Density` | Overall opacity. Above 0.5 the village disappears; don't. |
| `_ScrollSpeed` | UV scroll per second, xy only. |
| `_SoftEdges` | Fades the outer quarter of the card. |
