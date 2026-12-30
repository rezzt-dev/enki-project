FASE: 0

Desarrolla la FASE de la primera línea, y solo esa. Todo lo que sigue se refiere a ella.
Valores válidos: 0, 1A, 1B, 2, 3, 4, 5, 6, 6a, 6b, 6c, 6d, 6e, 7, 7a, 7b, 7c, 8.

## Proyecto
Enki (C#, .NET 8, Avalonia 12.1). Repositorio: /mnt/datos/repositorios/desktop-projects/enki-project
Rama: beta-v3.0. Tienes permiso para modificar esa carpeta y usar Git en ella.
Objetivo: la opción «Ajustes › Apariencia › Diseño de la interfaz › Mejorada». La predeterminada no cambia.

## Lee antes de tocar nada
1. /mnt/datos/repositorios/desktop-projects/enki-project/agents.md
2. /mnt/datos/repositorios/desktop-projects/enki-project/.docs/rework-interfaz/plan-interfaz-mejorada.md
   Alcance y puerta de la FASE, arquitectura (§3), skills (§6), decisiones (§7) y estado (§8).
3. /mnt/datos/repositorios/desktop-projects/enki-project/.docs/rework-interfaz/rework-interfaz-enki.md
   La especificación: síguela al pie de la letra en todo lo que toque a la FASE.
4. /mnt/datos/repositorios/desktop-projects/enki-project/.docs/rework-interfaz/skill-interfaces.md
   El método de trabajo del rework.

Si algo se contradice, mandan por este orden: este prompt, agents.md y el código, la especificación, el
plan, skill-interfaces.md y el resto de skills. En la convivencia de las dos interfaces manda el plan.
No uses .docs/agent-docs/ui-ux-audit.md ni .docs/project-info/analisis-proyecto/: están obsoletos.

## Skills
- skill-interfaces.md es obligatoria: aplica su protocolo (§8: reconocer, inspeccionar la interfaz
  renderizada, decidir, implementar, verificar e iterar) y su autoevaluación (§14, objetivo 90/100),
  puntuando solo lo que hayas visto en capturas.
- Además, lee y aplica las que el §6 del plan asigna a la FASE, en
  /mnt/datos/repositorios/desktop-projects/enki-project/.docs/skills/<nombre>/SKILL.md
- Que una skill diga que no pidas aprobación no anula las paradas ni las decisiones del plan.

## Antes de empezar
- Comprueba rama y estado. Los .md sin confirmar de .docs/rework-interfaz/ son míos: léelos, no los
  modifiques ni los confirmes. Si la rama no es la correcta o hay otros cambios sin guardar, para y avísame.
- Comprueba en §8 que las fases de las que depende están terminadas y que las decisiones que necesita
  (§7) están aprobadas. De la fase 2 en adelante hace falta mi aprobación de la 1B. Si falta algo,
  pregúntame y no sigas.
- Contrasta con el código cada ruta y nombre de los documentos.

## Desarrollo
- No te salgas de la FASE; lo que veas de otras, anótalo.
- No quites ni inventes funciones, ni toques vault, persistencia, Polar o herramientas del asistente.
- Sin colores, tamaños de texto ni radios sueltos en las vistas.
- Todo texto visible va en los siete recursos; en castellano, con ñ.
- Debe funcionar a 980 × 620 (también en alemán y francés), en claro, oscuro, alto contraste y redondeado,
  y solo con teclado.

## Verificación
Ejecuta las comprobaciones del §5 del plan y mira las capturas: la predeterminada igual que antes, la
mejorada conforme al §13 de la especificación. No debilites pruebas. Si no puedes ver algo, dilo.

## Cierre
- Anota en el plan el estado de la FASE (§8) y las decisiones que yo haya aprobado; actualiza changelog.md.
- Haz commit según agents.md, sin firmas, e intégralo en beta-v3.0 con un merge commit sin esperar a que
  te lo pida. No pises mis cambios; si hay conflicto, para. No integres trabajo a medias.
- Comprueba que compila en /mnt/datos/repositorios/desktop-projects/enki-project y dime el hash.
- No hagas push ni abras pull requests.
- En la 6 y la 7, haz sus entregas por orden, cada una con su commit e integración.
- Resume qué has hecho, qué has comprobado, qué queda y cuál es la fase siguiente. No la empieces.
