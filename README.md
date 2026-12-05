# Frack’s Spell Timers

Calculadora de cooldowns para League of Legends. Dictás el minuto en el que viste un hechizo, el rol y, si corresponde, el nombre del hechizo. La lista de timings activos queda en el portapapeles.

## Uso

1. Abrí `FrackSpellTimers.exe` en Windows de 64 bits.
2. Mantené **F8**, decí «trece veintidós jungla» y soltá. Queda `18:22jg`.
3. Después decí «quince veintisiete support». Queda `18:22jg, 20:27supp`.

Para cambiar la tecla, hacé clic en **Cambiar** y presioná la que quieras usar. Un sonido corto avisa que empezó a grabar y otro confirma que la lista se copió. Si preferís escribir, poné `13:22 jungla` y presioná Enter. Si omitís los segundos, se toman como `00`. Por ejemplo, «quince support» da `20:00supp` con aceleración 0.

Para ADC sirven «a de ce» y «ad carry». Para support sirven «sup» y «support». Las salidas son `top`, `jg`, `mid`, `adc` y `supp`. La cuenta regresiva de cada rol muestra el próximo hechizo que vence. El guion indica que no hay un timing registrado para ese rol.

Podés dictar el tiempo primero o al final. «Minuto tres once jungla» y «jungla tres once» se interpretan como `03:11jg` antes de sumar el cooldown.

Flash es el hechizo predeterminado. Para otro, decilo al final. Por ejemplo, `15:27 support ignite` produce `18:27supp ignite` con aceleración 0. La aceleración se configura antes de cargar el timing. Teleport puede devolver un rango según la variante y el nivel. En ese caso se conserva hasta el último segundo del rango.

## Reloj de partida

- **Manual.** Escribí el tiempo que ves en la partida, por ejemplo `14:02`, y tocá **Ajustar**. Podés corregirlo en cualquier momento.
- **Auto LoL.** Se activa al abrir el programa. La aplicación consulta la fase del cliente local cuando el juego todavía no ofrece el reloj. En partida toma `gameTime` de la API local de Riot. Si pierde la conexión, conserva la última muestra hasta recuperar el enlace.

Cuando Auto LoL encuentra el equipo rival y sus posiciones en la API local, aparece un retrato en cada tarjeta de rol confirmada. Podés decir «quince veinte Caitlyn» o «Caitlyn quince veinte». Si Caitlyn está en ADC, ambas frases dan `20:20adc` con aceleración 0. En modos sin posiciones asignadas, podés seguir usando los roles. Los retratos se obtienen del cliente o de [Data Dragon](https://developer.riotgames.com/docs/lol#data-dragon) y se guardan localmente.

Los timings vencen según ese reloj. Si el jungla gastó Flash a `13:22` y lo anotás a `14:02`, la lista copia `18:22jg` y la tarjeta muestra `04:20`. Sin una referencia de reloj, `?` indica que falta sincronizar la cuenta regresiva.

Una entrada para el mismo rol y hechizo reemplaza la anterior si corresponde a un uso igual o posterior. **Limpiar lista** borra los timings. Si copiaste otra cosa, se respeta ese contenido. Con **Copiar lista** podés volver a copiar los timings activos.

**Escribir · Asignar** permite elegir un segundo atajo. Abrí el chat o enfocá el campo de texto, pulsá la tecla y soltala. La lista vigente se escribe con el teclado activo de Windows y queda como borrador. El atajo conserva el portapapeles, y vos decidís cuándo enviar. Si ya habías asignado la segunda tecla, se conserva.

La primera vez, esperá a que aparezca **Whisper listo para escuchar**. Se descargan el motor y un modelo multilingüe Whisper large-v3-turbo de 574 MB. En los siguientes inicios se reutilizan. El audio del micrófono se procesa en la PC al soltar la tecla. Si se interrumpe la descarga, reabrí la aplicación con conexión para reintentar. La entrada manual sigue disponible.

## Compilar

Desde PowerShell en la carpeta del código:

```powershell
.\Build.ps1 -Check
```

El ejecutable queda en `bin/FrackSpellTimers.exe`. La opción `-Check` verifica los cooldowns, los vencimientos y la gramática de voz.

El historial de cambios está en [CHANGELOG.md](CHANGELOG.md).

La aplicación admite recursos locales junto al ejecutable. Las muestras PCM de 16 bits se leen de `Media/Sounds/` y los iconos PNG de `Media/Roles/`. Si falta una muestra, se usa un sonido integrado. Si falta un icono, la tarjeta muestra el nombre del rol.

## Referencias

- [Cooldown base de Flash](https://wiki.leagueoflegends.com/en-us/Flash)
- [Variantes de Teleport](https://wiki.leagueoflegends.com/en-us/Teleport)
- [Cambios al Teleport de top en el parche 26.19](https://www.leagueoflegends.com/en-us/news/game-updates/league-of-legends-patch-26-19-notes/)
