using System.Linq;

namespace UsmModTool.Gui
{
    /// <summary>English, with Spanish as an option. The core writes its messages in Spanish; Of() turns them into English by phrases.</summary>
    static class Text
    {
        public static bool English = true;
        public static string T(string es, string en) => English ? en : es;
        public static string Of(string message)
        {
            if (!English || message == null) return message;
            foreach (var p in ordered) message = message.Replace(p[0], p[1]);
            return message;
        }

        static readonly string[] phrases =
        {
            "Formato de imagen no soportado. Usá PNG, JPG, BMP o DDS (DXT1, DXT3, DXT5).", "Unsupported image format. Use PNG, JPG, BMP or DDS (DXT1, DXT3, DXT5).",
            "No es una textura DDS.", "Not a DDS texture.", "DDS con un tamaño inválido.", "DDS with an invalid size.", "DDS cortado.", "The DDS is cut short.", "Formato de DDS no soportado.", "Unsupported DDS format.",
            "La malla ", "The mesh ", " no tiene triángulos.", " has no triangles.", "Ese modelo no tiene huesos.", "That model has no bones.",
            "Los huesos de este modelo no tienen nombres conocidos: exportá el modelo entero.", "The bones of this model have no known names: export the whole model.",
            "Ahí no está el juego. Elegí la carpeta que tiene USM.exe y la carpeta Data.", "The game is not there. Choose the folder that has USM.exe and the Data folder.",
            "El juego no tiene un pack llamado ", "The game has no pack called ",
            "Windows no deja escribir en la carpeta del juego. Cerrá el juego, o abrí la herramienta como administrador.", "Windows will not let it write in the game folder. Close the game, or run the tool as administrator.",
            "No se pudo escribir ", "Could not write ", "¿Está abierto el juego?", "Is the game open?",
            "amalga_PC.PAK no es el de la versión de PC conocida.", "amalga_PC.PAK is not the one of the known PC version.", "amalga_PC.PAK dañado.", "amalga_PC.PAK is damaged.",
            "Los modelos instalados necesitan demasiada memoria para el juego (más de 512 MB). Usá texturas o mallas más chicas.", "The installed models need too much memory for the game (over 512 MB). Use smaller textures or meshes.",
            "Solo se admite glTF 2.0.", "Only glTF 2.0 is supported.", "El archivo no es un glTF válido.", "The file is not a valid glTF.", "Exportalo como glTF Binary (.glb).", "Export it as glTF Binary (.glb).",
            "El modelo usa la extensión ", "The model uses the extension ", "Exportalo sin compresión (sin Draco, sin meshopt).", "Export it without compression (no Draco, no meshopt).",
            "Falta el bloque de datos del GLB.", "The data block of the GLB is missing.", "El modelo apunta a un archivo fuera de su carpeta: ", "The model points to a file outside its folder: ",
            "Falta un archivo del modelo: ", "A file of the model is missing: ", "La jerarquía del modelo tiene un ciclo.", "The hierarchy of the model has a loop.",
            "El glTF tiene un dato con un tipo inesperado.", "The glTF has data of an unexpected type.", "El glTF está cortado.", "The glTF is cut short.",
            "El modelo tiene coordenadas inválidas (NaN).", "The model has invalid coordinates (NaN).", "El modelo tiene caras que apuntan a vértices inexistentes.", "The model has faces that point to missing vertices.",
            "El pack no tiene ese modelo.", "The pack does not have that model.", "El pack no tiene la malla ", "The pack does not have the mesh ",
            " usa un formato de vértice que solo se puede exportar.", " uses a vertex format that can only be exported.", "El archivo no tiene ninguna malla con triángulos.", "The file has no mesh with triangles.",
            " toma sus materiales de otro archivo y no se puede reemplazar.", " takes its materials from another file and cannot be replaced.",
            "Textura de ", "Texture of ", " vértices, ", " vertices, ", " triángulos, ", " triangles, ", " secciones. Pack: ", " sections. Pack: ",
            "El modelo tiene pesos sobre un hueso inexistente.", "The model has weights on a missing bone.", "Tamaño ajustado al modelo original: ", "Size adjusted to the original model: ",
            "Se ignoran los pesos del modelo y se copian los del original por cercanía.", "The weights of the model are ignored and the original's are copied from the closest points.",
            "El modelo no trae huesos: se copian los pesos del original por cercanía.", "The model has no bones: the original's weights are copied from the closest points.",
            "Ningún hueso del modelo se pudo emparejar con los del juego. Usá los nombres de la plantilla de huesos, completá la tabla de huesos o activá \"Copiar pesos del original\".",
            "No bone of the model could be matched to the game's. Use the names of the bone template, fill in the bone table or turn on \"Copy the weights of the original\".",
            "Huesos: ", "Bones: ", " emparejados por nombre", " matched by name", "; los demás siguen a otro hueso: ", "; the others follow another bone: ",
            "Aviso: ", "Warning: ", " vértices sin peso quedaron pegados a la pelvis.", " vertices without weight were attached to the pelvis.",
            "los huesos del modelo no están donde los pone el juego (diferencia de ", "the bones of the model are not where the game puts them (difference of ", ") y el ajuste de pose está apagado.", ") and the pose adjustment is off.",
            "Los huesos del modelo estaban en otra posición: se llevó a la pose del juego", "The bones of the model were somewhere else: it was moved to the game's pose", " y se escaló ", " and scaled ",
            "El modelo original no tiene pesos para copiar.", "The original model has no weights to copy.", "Malla dañada: ", "Damaged mesh: ", "texto fuera del archivo.", "text outside the file.",
            "demasiados huesos o niveles.", "too many bones or levels.", "paleta de huesos.", "bone palette.", "hueso fuera de la paleta.", "bone outside the palette.", "índice fuera de rango.", "index out of range.",
            "No es una malla PCMESH.", "Not a PCMESH mesh.", "Versión de malla desconocida.", "Unknown mesh version.", "Formato de vértice desconocido: ", "Unknown vertex format: ", "Tipo de primitiva desconocido.", "Unknown primitive type.",
            "El modelo no tiene triángulos.", "The model has no triangles.", "Error interno: sección demasiado grande.", "Internal error: section too big.",
            "No es un PCPACK de la versión de PC de Ultimate Spider-Man.", "Not a PCPACK of the PC version of Ultimate Spider-Man.", "No es un PCPACK de PC", "Not a PC PCPACK", "Cabecera de PCPACK desconocida.", "Unknown PCPACK header.",
            "Directorio dañado", "Damaged directory", "Archivo cortado: ", "The file is cut short: ", "La clave de control del directorio no coincide.", "The check key of the directory does not match.",
            "Este pack usa grupos de recursos que la herramienta no conoce.", "This pack uses resource groups that the tool does not know.", "Tipo de recurso fuera de rango.", "Resource type out of range.",
            "Un recurso supera el máximo de 16 MB del formato.", "A resource is over the format's limit of 16 MB.", "Demasiados recursos en el pack.", "Too many resources in the pack.",
            "El recurso ", "The resource ", " comparte bytes con otro y no se puede reemplazar.", " shares bytes with another one and cannot be replaced.", "Recurso fuera del pack: ", "Resource outside the pack: ",
            "Tabla de recursos desordenada.", "Resource table out of order.", "Malla sin su fila genérica: ", "Mesh without its generic row: ", "Malla fuera del índice: ", "Mesh outside the index: ", "Material fuera del índice: ", "Material outside the index: ",
            "Ningún pack tiene esa textura.", "No pack has that texture.",
            "Esqueleto no reconocido.", "Unknown skeleton.", "Archivo dañado: lectura fuera de rango", "Damaged file: read out of range", "Archivo dañado: bloque fuera de rango.", "Damaged file: block out of range.",
            "Hay un hueso o un objeto con escala cero.", "A bone or an object has a scale of zero.", "No entiendo ", "I do not understand ", "Falta el valor de ", "Missing value of ", "Falta ", "Missing ", "Orden desconocida.", "Unknown command.",
            "El pack ", "The pack ", " no tiene una malla llamada ", " has no mesh called ", ". Usá \"", ". Use \"", "Instalado en ", "Installed in ", "Listo: ", "Done: ", " packs restaurados", " packs restored", "Índice actualizado", "Index updated", " texturas", " textures",
            " vértices", " vertices", " triángulos", " triangles", " huesos", " bones", "(solo exportar)", "(export only)"
        };
        static readonly string[][] ordered = Enumerable.Range(0, phrases.Length / 2).Select(i => new[] { phrases[i * 2], phrases[i * 2 + 1] }).OrderByDescending(p => p[0].Length).ToArray();
    }
}
