# Changelog

## 0.13

- El reconocimiento adapta la ventana de audio a la duración del dictado. El segundo intento conserva un margen mayor para frases difíciles.

## 0.12 · 2026-12-04

- Dictado local con Whisper multilingüe. Se descarga y verifica al primer inicio y recibe los nombres de los rivales de esa partida.
- Los comandos válidos se calculan directamente desde la transcripción. El motor prioriza números, roles, hechizos y los campeones presentes durante la transcripción. Se admiten signos de puntuación y el mismo rol repetido a ambos lados del tiempo.

## v0.11 — 2026-12-04

- El micrófono queda preparado entre pulsaciones. Cada dictado se procesa en orden, incluso si el siguiente empieza antes de que termine el reconocimiento anterior.
- Se ajustó el nivel de los audios bajos y el margen alrededor de cada frase. Los comandos admiten más formas de decir tiempos cortos, posiciones y nombres de campeones.
- Si quedan dos interpretaciones cercanas se vuelve a evaluar el audio con dictado libre. El reloj de partida ayuda a desempatar minutos que suenan parecidos.

## v0.10 — 2026-12-02

- Auto LoL muestra los campeones rivales en sus posiciones asignadas y habilita sus nombres para el dictado y la entrada manual.
- Se puede decir el tiempo antes o después del rol o campeón. La lista sigue mostrando el rol.
- Se ajustó la interpretación de minutos de un dígito y se da prioridad a las palabras reconocidas antes de usar el texto formateado por Windows.

## v0.9 — 2026-12-02

- El atajo de escritura acepta cualquier ventana en primer plano, incluidas las del cliente y el juego.
- La lista se escribe con las teclas de la distribución activa de Windows. Conserva la pausa entre caracteres y queda en el campo como borrador.

## v0.8 — 2026-12-02

- El atajo de escritura se ejecuta al soltar la tecla. Cada carácter tiene su propia pulsación y liberación, con una pausa breve para que el campo de texto lo procese.
- Se evita superponer dos escrituras y se avisa si cambia el foco antes de terminar.
- El rótulo de Teleport de top y el selector quedan alineados y separados.

## v0.7 · 2026-12-02

- Se corrigió el dictado de tiempos completos. Acepta números enteros y dígitos separados, alias como «de carry» y variantes con «con» o «y».
- El segundo atajo escribe los timings vigentes en el campo enfocado. Usa un lote de teclado y conserva la tecla configurada en versiones anteriores.
- Se corrigió el dibujo del selector de Teleport y de su menú.

## v0.6 · 2026-12-02

- Auto LoL arranca habilitado. El reloj distingue selección, carga y partida, y cuenta desde el primer `gameTime` válido del juego.
- Se acota el avance visual entre muestras del reloj. Los vencimientos usan el tiempo confirmado y la cuenta se detiene si se pierde la conexión.
- Se puede configurar una segunda tecla para copiar los timings. En Discord de escritorio, pega la lista en el campo que esté enfocado.

## v0.5 · 2026-11-30

- Los tiempos restantes se calculan con el reloj de partida. Anotar un hechizo tarde ya no le suma segundos al cooldown.
- Se puede ajustar el reloj manualmente o leer `gameTime` con **Auto LoL**. Sin un reloj sincronizado, la tarjeta muestra `?` y la lista conserva la hora de disponibilidad.
- **Copiar lista** vuelve a copiar los timings activos al portapapeles de Windows.

## v0.4 · 2026-11-30

- Se agregaron sonidos cortos para botones, teclas, cambios de valor, inicio de grabación y copia.
- La fila de roles admite iconos. Las tarjetas se ampliaron para dar más espacio al icono y a la cuenta regresiva.
- Se unificaron los colores de los campos y botones. La aceleración y el nivel de TP tienen controles `−` y `+` y conservan la entrada por teclado.

## v0.3 · 2026-11-30

- Se puede grabar la tecla para hablar con **Cambiar**. Acepta letras, números, teclado numérico y teclas de función.
- Dos sonidos cortos indican que empezó la grabación y que la lista ya quedó copiada.
- Los segundos son opcionales. «Quince support» cuenta como `15:00 support`. Se redujo la espera de cierre del reconocedor y se ajustó el umbral de confianza.
- La fila de roles muestra cuánto falta para el próximo hechizo anotado de cada uno. Se achicó la ventana y se quitaron los textos de ejemplo de la cabecera.

## v0.2 · 2026-11-30

- El portapapeles copia una sola línea con todos los timings activos, por ejemplo `18:22jg, 20:27supp`. Flash queda implícito.
- Cada entrada se borra al terminar su cooldown. Si se vuelve a cargar el mismo rol y hechizo, se actualiza el timing anterior.
- Si copiaste otra cosa, los vencimientos se reflejan solo en la ventana. El botón **Limpiar lista** reinicia los timings entre partidas.
- Se agregaron «AD carry», «ADC», «sup» y «support» como entradas. Support se abrevia `supp`.

## v0.1 · 2026-11-30

- Primera versión para Windows con dictado en español al mantener una tecla y entrada por teclado.
- Cálculo de Flash y otros hechizos con aceleración configurable. Teleport muestra un rango cuando faltan datos para calcular su cooldown exacto.
