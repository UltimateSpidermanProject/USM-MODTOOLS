# USM Mod Tool

*[English version](README.md)*

Herramienta para **ver, exportar e importar los modelos de Ultimate Spider-Man (PC, 2005)**, con sus huesos y sus texturas.
Trabaja sobre los archivos del juego original (`USM.exe`): no hace falta ningún otro programa ni parche para que los cambios se vean.

- Exporta cualquier modelo a `.glb` (se abre en Blender) con el esqueleto, los pesos y las texturas.
- Importa tu modelo `.glb` en el lugar de uno del juego, lo empareja con sus huesos y lo instala.
- Da una plantilla con los huesos del personaje que elijas, para armar un modelo desde cero.
- Reproduce las animaciones del juego, también sobre tu modelo antes de instalarlo.
- Muestra las texturas, las guarda como PNG y las reemplaza.
- Dibuja los personajes con el shader del juego (sombreado y contorno de tinta), que se puede apagar.
- Guarda los archivos originales y los devuelve con un botón.
- Modo claro y oscuro, español e inglés.

![La ventana de importar, con el maniquí de ejemplo](example/window.png)

> Este proyecto **no incluye nada del juego**: necesitás tu propia copia instalada. No lo compartas con modelos ni packs del juego adentro.

## Instalación

1. Bajá el `.zip` de *Releases* y descomprimilo en cualquier carpeta.
2. Abrí `UsmModTool.exe` (Windows 10 u 11; no necesita instalar nada).
3. **Carpeta del juego…** → elegí el `USM.exe` de tu juego.

Si el juego está en `Archivos de programa`, abrí la herramienta como administrador, o Windows no la va a dejar guardar.

## En cinco minutos

1. La lista trae todos los modelos del juego. Buscá un personaje, por ejemplo `ultimate_spiderman000`. Tocando el título de una columna se ordena; el cuadro de arriba deja solo los modelos con huesos.
   La herramienta abre en inglés: el botón **Español** está arriba a la derecha.
2. **Exportar modelo…** y abrilo en Blender (*Archivo → Importar → glTF 2.0*).
3. Cambialo. Dejá los huesos donde están.
4. *Archivo → Exportar → glTF 2.0*, formato **glb**.
5. En la herramienta, con el mismo personaje elegido, **Importar modelo…**. Se abre una ventana con el resultado; si está bien, **Instalar en el juego**.
6. Abrí el juego. Para volver atrás: **Restaurar originales**.

El juego tiene que estar cerrado mientras instalás.

## El visor

- **Arrastrar** gira, la **rueda** acerca y el **botón derecho** mueve.
- **Animaciones**: están a la derecha, con buscador. Son las propias del personaje y las que comparte con otros. *Pose base* vuelve a la T. En la ventana de importar se prueban sobre tu modelo: es la mejor forma de encontrar pesos mal puestos.
- **Shaders del juego**: prendido, el personaje se ve con el tinte, el sombreado y el brillo del juego. Apagado, con una luz simple que deja ver mejor la forma. **Contorno** prende o apaga la línea de tinta. No incluye las luces de cada escenario.
- **Texturas**: las del modelo o todas las del pack. **Guardar como PNG…**, editala y después **Reemplazar…**: cambia en todos los packs que la usan. Para cambiar solo colores no hace falta Blender.

---

# Cómo hacer un modelo nuevo

El juego mueve **su propio esqueleto**, con sus propias animaciones. Eso no se puede cambiar: lo que hacés es vestir ese esqueleto con otra malla.
Por eso lo importante es que cada parte de tu modelo esté pegada al hueso correcto.

Hay tres caminos, del más fácil al que da mejor resultado.

### A. Tu modelo no tiene huesos

Importalo tal cual. La herramienta lo ajusta al tamaño del original y copia los pesos de los puntos más cercanos.
Tiene que estar **en la misma pose que el original** (brazos abiertos en T, mirando al frente). Sirve para modelos con proporciones parecidas.

### B. Tu modelo ya tiene otro esqueleto

Mixamo, Unreal, Valve/Source, Rigify y los nombres comunes de Blender se reconocen solos. En la ventana de importar hay una tabla:
a la izquierda, los huesos de tu modelo; a la derecha, el hueso del juego con el que se mueve cada uno. Corregí lo que haga falta.

- `(el de su padre)` quiere decir que ese hueso sigue a su padre. Es lo correcto para pelo, capas, armas o huesos de la cara.
- Si las articulaciones no coinciden (otra pose, otra altura), la herramienta lleva el modelo a la pose del juego.
- **Guardar tabla…** la deja en un archivo para la próxima vez. Es texto simple:

```
# hueso de tu modelo = hueso del juego
mixamorig:Hips = PELVIS
mixamorig:LeftArm = L_UPPERARM
pelo_01 =
```

### C. Desde cero, con el esqueleto del juego (recomendado)

1. Elegí el personaje que vas a reemplazar y tocá **Exportar solo huesos…**. Sale un `.glb` con el esqueleto exacto y un maniquí de guía.
   En la carpeta `example` hay uno ya hecho, con los huesos de Spider-Man.
2. Importalo en Blender. Vas a ver una armadura y el maniquí: cada pieza del maniquí está pegada a un solo hueso, así se entiende qué mueve cada uno.
3. Poné tu malla encima. Acomodá **la malla a los huesos**, no los huesos a la malla.
4. Emparentá (paso siguiente), borrá el maniquí y exportá.

## Emparentar la malla con los huesos en Blender

1. Seleccioná tu malla y aplicá sus transformaciones: `Ctrl+A` → *All Transforms*.
2. Con la malla seleccionada, `Shift`+clic en la armadura (la armadura queda última).
3. `Ctrl+P` → **With Automatic Weights**. Blender crea un grupo de vértices por hueso, con el nombre del hueso.
4. Probalo en *Pose Mode*: girá un brazo, una pierna, la cabeza. Con `Alt+R` vuelven a su lugar.
5. Corregí en *Weight Paint* lo que se deforme mal: axilas, cadera, dedos.

Las partes rígidas (un casco, una mochila) quedan mejor con **un solo hueso a peso 1**: seleccioná sus vértices y asignalos al grupo de ese hueso.
También podés dejar el objeto como hijo directo del hueso (`Ctrl+P` → *Bone*).

### Reglas de los pesos

| Regla | Por qué |
|---|---|
| Los grupos de vértices se llaman igual que los huesos | Es como se emparejan |
| Hasta **4 huesos por vértice** | Es lo que admite el juego. Si hay más, quedan los 4 más fuertes |
| Ningún vértice sin peso | Los que no tienen quedan pegados a la pelvis, y la herramienta avisa cuántos son |
| No renombres, borres ni muevas huesos | El esqueleto del juego no cambia: si los movés, la herramienta deforma la malla para volver a ponerlos en su lugar |
| Los huesos nuevos no tienen animación | Se permiten, pero siguen a su padre |

El límite de huesos por pieza que tiene el juego (20) lo resuelve la herramienta, cortando la malla en partes.

## Los huesos

`L_` es la izquierda **del personaje** y `R_` la derecha. En Blender, el personaje mira hacia vos en la vista frontal (`Numpad 1`), así que su izquierda está a tu derecha.

```
PELVIS                       cadera; de acá cuelga todo
├─ SPINE                     panza
│  └─ SPINE1                 costillas
│     └─ SPINE2              pecho
│        ├─ NECK             cuello
│        │  └─ HEAD          cabeza
│        ├─ L_CLAVICLE       hombro
│        │  └─ L_UPPERARM    brazo
│        │     └─ L_FOREARM  antebrazo
│        │        ├─ L_FORE_TWIST_0 … giro de la muñeca
│        │        └─ L_HAND  mano
│        │           ├─ L_FINGER_0 → 01 → 02   pulgar
│        │           ├─ L_FINGER_1 → 11 → 12   índice
│        │           ├─ L_FINGER_2 → 21 → 22   medio
│        │           ├─ L_FINGER_3 → 31 → 32   anular
│        │           └─ L_FINGER_4 → 41 → 42   meñique
│        └─ R_CLAVICLE …     lo mismo del lado derecho
├─ L_THIGH                   muslo
│  └─ L_CALF                 pantorrilla
│     └─ L_FOOT              pie
│        └─ L_TOE            punta del pie
└─ R_THIGH …
```

- No todos los personajes tienen todos: muchos matones tienen menos dedos. La plantilla trae los que hay.
- `FORE_TWIST` reparte el giro del antebrazo. Si tu modelo no los usa, no pasa nada: usá `FOREARM` y `HAND`.
- Los demás (`camera_root`, `shake_root`, `…_prop_hand`, `… pivot`, `bone_N`) son ayudas del juego. No les des peso.
- Algunos personajes tienen huesos propios: pelo, saco, tentáculos.

## Materiales y texturas

- Un material de Blender = un material del juego. Conectá la imagen al *Base Color* de un *Principled BSDF*.
- Si no tocás un material exportado, el juego sigue usando el original. Si cambiás la imagen, se crea uno nuevo.
- Solo se usa el color. Mapas de normales, brillo o metal no existen en este juego.
- La imagen puede ser PNG o JPG, de cualquier tamaño; se convierte al formato del juego. 1024 alcanza para un personaje.
- Las texturas de personajes son opacas: no hay transparencia.

## Antes de exportar desde Blender

- Formato **glTF Binary (.glb)**.
- *Transform → +Y Up*: activado (viene así).
- *Data → Mesh → Apply Modifiers*: activado, si usás modificadores.
- *Data → Armature → Export Deformation Bones Only*: **desactivado**.
- *Data → Skinning*: activado.
- Las animaciones no se importan; podés desactivarlas.

¿Tu modelo es `.fbx`, `.obj` o `.dae`? Abrilo en Blender y exportalo como `.glb`.

## Límites

- Se **reemplazan** modelos; no se agregan personajes nuevos al juego ni a sus menús.
- Los personajes importados no mueven la cara en las escenas: el juego guarda esos gestos punto por punto para la malla original.
- Un personaje puede tener varias mallas (`…000`, `…001`, `…002`): son partes o versiones de otros momentos. Miralas en el visor antes de elegir cuál cambiar.
- Los modelos en gris de la lista (agua, algunos interiores) solo se pueden exportar.
- Los personajes originales tienen entre 2.000 y 12.000 triángulos. La herramienta acepta más, pero es un programa de 32 bits de 2005: si el juego se cierra al cargar, reducí la malla o las texturas.

## Problemas comunes

| Qué pasa | Qué hacer |
|---|---|
| Una parte queda estirada hacia el piso o la cintura | Vértices sin peso, o un hueso mal emparejado en la tabla |
| El modelo aparece negro o blanco | El material no tiene una imagen conectada al *Base Color* |
| Zonas negras sobre el modelo | Es el sombreado de tinta del juego, que depende de hacia dónde mira cada cara; los personajes originales también lo tienen. Miralo en el visor con *Shaders del juego*. Si quedó mal repartido, revisá las normales (*Shade Smooth*) |
| Se ve por dentro | Normales al revés: en Blender, *Edit Mode* → `Shift+N` |
| No aparecen las animaciones | Falta `usm_anim.dll` al lado de `UsmModTool.exe`: descomprimí el zip entero |
| Los brazos quedan torcidos | El modelo está en otra pose. Activá *Llevarlo a la pose…* o acomodalo a los huesos en Blender |
| "Windows no deja escribir" | Cerrá el juego, o abrí la herramienta como administrador |
| El juego no abre después de instalar | **Restaurar originales**. Si copiaste packs a mano, usá `sync` (abajo) |

Los originales están en `Data\packs\_respaldo_UsmModTool`, dentro de la carpeta del juego. No la borres mientras tengas algo instalado.

## Desde la consola

```
UsmModTool list     --game "C:\Juegos\USM"
UsmModTool export   --game "C:\Juegos\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000 --out spidey.glb
UsmModTool template --game "C:\Juegos\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000 --out huesos.glb
UsmModTool import   --game "C:\Juegos\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000 --model nuevo.glb --everywhere --install
UsmModTool retexture --game "C:\Juegos\USM" --texture us_body_high --image nueva.png
UsmModTool anims    --game "C:\Juegos\USM" --pack ULTIMATE_SPIDERMAN --mesh ultimate_spiderman000
UsmModTool restore  --game "C:\Juegos\USM"
UsmModTool sync     --game "C:\Juegos\USM"
```

`UsmModTool help` muestra todas las opciones. `sync` hace falta solo si copiás archivos `.PCPACK` a mano: el juego lee de un índice el tamaño de cada uno.

## Compartir tu mod

Compartí tu **`.glb`** y, si hiciste una, la tabla de huesos. No compartas los `.PCPACK` ni los modelos exportados: tienen contenido del juego.

## Compilar

Con el [SDK de .NET](https://dotnet.microsoft.com/download): `dotnet build src -c Release`.
`UsmModTool selftest --game CARPETA` prueba la herramienta contra todos los packs de tu copia, sin escribir en ella.

`usm_anim.dll` lee las animaciones y tiene que estar al lado del programa. Sus fuentes, que vienen de OpenUSM, están en `src/Anim`; `compilar.sh` la rehace en Linux o WSL.

---

Proyecto hecho por fans, sin relación con Activision, Treyarch, Beenox ni Marvel. Spider-Man y Ultimate Spider-Man son marcas de sus dueños.
