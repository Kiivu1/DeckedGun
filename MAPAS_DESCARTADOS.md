# Mapas descartados

Esta rama guarda los mapas que ya no forman parte del juego. **No se hace merge con `main`.**

- La Arena, El Laberinto, Las Alturas, El Anillo y Las Fortalezas (`Assets/Scenes/Mapas/Mapa_*.unity`)
- La Armería, el mapa bonus (`Assets/Scenes/Mapas/Bonus_LaArmeria.unity`)

Sus materiales y mallas están en `Assets/Marc/Mapa/` (Armeria, Castillos, Coliseo, Cumbres, Laberinto y Volcan) y sus cartas en
`Assets/Marc/Mapas/Cartas/`. Los mapas del juego son La Imprenta, La Cámara Acorazada y El Gran Casino.

Para recuperar uno, traer solo sus archivos: `git checkout mapas-descartados -- <archivos>`.
