@{
    # Template arguments are inserted after lookup. Never translate user data.
    EmptyRule = @{ en='Choose a single field and ''Innehåller'', ''Innehåller inte'' or ''Är exakt'' for an empty value.'; es='Para un valor vacío, elige un campo y ''Innehåller'', ''Innehåller inte'' o ''Är exakt''.'; sv='Välj ett enskilt fält och Innehåller, Innehåller inte eller Är exakt för ett tomt värde.' }
    MissingValue = @{ en='Enter a search value or use TOM for an empty field.'; es='Escribe un valor de búsqueda o usa TOM para un campo vacío.'; sv='Ange ett sökvärde eller använd TOM för ett tomt fält.' }
    MissingExe = @{ en='MyLibrary.exe is missing. Use the module from the release folder.'; es='Falta MyLibrary.exe. Usa el módulo de la carpeta de distribución.'; sv='MyLibrary.exe saknas. Använd modulen från releasemappen.' }
    RemoveRoot = @{ en='Unregister library and remove its index entries'; es='Quitar la biblioteca y borrar sus entradas del índice'; sv='Avregistrera bibliotek och rensa dess indexposter' }
    MissingFolder = @{ en='The library or folder does not exist.'; es='La biblioteca o carpeta no existe.'; sv='Biblioteket eller mappen finns inte.' }
    RecurseRequired = @{ en='The folder has subfolders. Specify -Recurse to remove the entire subtree.'; es='La carpeta tiene subcarpetas. Usa -Recurse para eliminar todo el árbol.'; sv='Mappen har undermappar. Ange -Recurse för att ta bort hela underträdet.' }
    RemoveFolder = @{ en='Remove from the library tree'; es='Quitar del árbol de bibliotecas'; sv='Ta bort ur biblioteksträdet' }
    ConfirmChildren = @{ en='Remove all subfolders and their file links?'; es='¿Quitar todas las subcarpetas y sus enlaces a archivos?'; sv='Ta bort alla undermappar och deras fillänkar?' }
    ConfirmLinks = @{ en='Remove the folder and its file links?'; es='¿Quitar la carpeta y sus enlaces a archivos?'; sv='Ta bort mappen och dess fillänkar?' }
    WriteTag = @{ en='Write ID3 field {0}'; es='Escribir el campo ID3 {0}'; sv='Skriv ID3-fältet {0}' }
    ApiError = @{ en='MyLibrary could not complete the command. {0}'; es='MyLibrary no pudo completar el comando. {0}'; sv='MyLibrary: {0}' }
    UnknownLibrary = @{ en='Library ''{0}'' does not exist. List libraries with Get-MyLibraryRoot.'; es='La biblioteca ''{0}'' no existe. Usa Get-MyLibraryRoot para ver las bibliotecas.'; sv='Biblioteket ''{0}'' finns inte. Lista biblioteken med Get-MyLibraryRoot.' }
    AmbiguousLibrary = @{ en='Several libraries are named ''{0}''. Specify the full library path.'; es='Hay varias bibliotecas llamadas ''{0}''. Indica la ruta completa.'; sv='Flera bibliotek heter ''{0}''. Ange bibliotekets fullständiga sökväg.' }
    InvalidValue = @{ en='Invalid value for {0}.'; es='Valor no válido para {0}.'; sv='Ogiltigt värde för {0}.' }
    InvalidMode = @{ en='Invalid comparison for {0}.'; es='Comparación no válida para {0}.'; sv='Ogiltig jämförelse för {0}.' }
    MissingTrack = @{ en='File not found in the index: {0}'; es='Archivo no encontrado en el índice: {0}'; sv='Filen finns inte i indexet: {0}' }
    MissingLink = @{ en='There is no direct link in this folder. Select the folder containing the link: {0}'; es='No hay un enlace directo en esta carpeta. Selecciona la carpeta que contiene el enlace: {0}'; sv='Filen saknar en direkt länk i mappen. Välj mappen där länken ligger: {0}' }
    EmptyQuery = @{ en='Empty query.'; es='Consulta vacía.'; sv='Tom sökfråga.' }
    TagArguments = @{ en='Specify a file, tag field and value.'; es='Indica el archivo, el campo de etiqueta y el valor.'; sv='Ange fil, taggfält och värde.' }
    MissingIndex = @{ en='Library index not found.'; es='No se encontró el índice de la biblioteca.'; sv='Biblioteksindexet saknas.' }
    InvalidId = @{ en='Specify a valid folder ID.'; es='Indica un ID de carpeta válido.'; sv='Ange ett giltigt mapp-id.' }
    Destination = @{ en='Choose a destination folder.'; es='Elige una carpeta de destino.'; sv='Välj målmapp.' }
    PathRequired = @{ en='Specify a file path.'; es='Indica la ruta del archivo.'; sv='Ange filsökväg.' }
    FolderCommand = @{ en='Unknown folder command.'; es='Comando de carpeta desconocido.'; sv='Okänt mappkommando.' }
    SearchStep = @{ en='Invalid search rule. Create it with New-MyLibraryRule.'; es='Regla de búsqueda no válida. Créala con New-MyLibraryRule.'; sv='Ogiltigt söksteg. Skapa steget med New-MyLibraryRule.' }
    SearchCommand = @{ en='Unknown search command.'; es='Comando de búsqueda desconocido.'; sv='Okänt sökkommando.' }
    NameRequired = @{ en='Enter a name.'; es='Escribe un nombre.'; sv='Ange ett namn.' }
    FolderGone = @{ en='The library or folder no longer exists.'; es='La biblioteca o carpeta ya no existe.'; sv='Biblioteket eller mappen finns inte längre.' }
    Cycle = @{ en='Choose a folder outside the subtree being moved.'; es='Elige una carpeta fuera del árbol que se va a mover.'; sv='Välj en mapp utanför det flyttade underträdet.' }
    Children = @{ en='The folder contains subfolders.'; es='La carpeta contiene subcarpetas.'; sv='Mappen innehåller undermappar.' }
    Links = @{ en='The folder contains file links.'; es='La carpeta contiene enlaces a archivos.'; sv='Mappen innehåller fillänkar.' }
    TagField = @{ en='Select an ID3 field on an indexed MP3 or AIF file.'; es='Elige un campo ID3 de un archivo MP3 o AIF indexado.'; sv='Välj ett ID3-fält på en indexerad MP3- eller AIF-fil.' }
    ReadError = @{ en='The file is missing from the index or has a read error.'; es='El archivo no está en el índice o tiene un error de lectura.'; sv='Filen saknas i indexet eller har ett läsfel.' }
    ReadOnly = @{ en='The file is read-only.'; es='El archivo es de solo lectura.'; sv='Filen är skrivskyddad.' }
    TagChanged = @{ en='The tag has changed. Reload the list.'; es='La etiqueta ha cambiado. Vuelve a cargar la lista.'; sv='Taggen har ändrats. Läs om listan.' }
    PreviewChanged = @{ en='The tag has changed since the preview.'; es='La etiqueta ha cambiado desde la vista previa.'; sv='Taggen har ändrats sedan förhandsvisningen.' }
    CannotCreate = @{ en='Could not create the ID3 tag.'; es='No se pudo crear la etiqueta ID3.'; sv='Kan inte skapa ID3-taggen.' }
    IndexChanged = @{ en='The file or index has changed. Reload the list.'; es='El archivo o el índice ha cambiado. Vuelve a cargar la lista.'; sv='Filen eller indexet har ändrats. Läs om listan.' }
    UnknownTag = @{ en='Unknown tag field.'; es='Campo de etiqueta desconocido.'; sv='Okänt taggfält.' }
    Energy = @{ en='Energy must be an integer from 1 to 10 or blank.'; es='La energía debe ser un entero del 1 al 10 o quedar vacía.'; sv='Energi ska vara ett heltal mellan 1 och 10, eller tomt.' }
    Positive = @{ en='Enter a positive integer or clear the field.'; es='Escribe un entero positivo o vacía el campo.'; sv='Ange ett positivt heltal eller töm fältet.' }
    Labels = @{
        'OCH' = @{ en='And'; es='Y'; sv='Och' }
        'ELLER' = @{ en='Or'; es='O'; sv='Eller' }
        'INTE' = @{ en='Not'; es='No'; sv='Inte' }
        'Alla vanliga' = @{ en='Common fields'; es='Campos habituales'; sv='Alla vanliga' }
        'Filnamn' = @{ en='File name'; es='Nombre de archivo'; sv='Filnamn' }
        'Artist' = @{ en='Artist'; es='Artista'; sv='Artist' }
        'Titel' = @{ en='Title'; es='Título'; sv='Titel' }
        'Album' = @{ en='Album'; es='Álbum'; sv='Album' }
        'Albumartist' = @{ en='Album artist'; es='Artista del álbum'; sv='Albumartist' }
        'Kommentar' = @{ en='Comment'; es='Comentario'; sv='Kommentar' }
        'År' = @{ en='Year'; es='Año'; sv='År' }
        'Genre' = @{ en='Genre'; es='Género'; sv='Genre' }
        'Spårnummer' = @{ en='Track number'; es='Número de pista'; sv='Spårnummer' }
        'Disknummer' = @{ en='Disc number'; es='Número de disco'; sv='Disknummer' }
        'Kompositör' = @{ en='Composer'; es='Compositor'; sv='Kompositör' }
        'BPM' = @{ en='BPM'; es='BPM'; sv='BPM' }
        'Key' = @{ en='Key'; es='Tonalidad'; sv='Key' }
        'Energi' = @{ en='Energy'; es='Energía'; sv='Energi' }
        'Sökväg' = @{ en='Path'; es='Ruta'; sv='Sökväg' }
        'Storlek' = @{ en='Size'; es='Tamaño'; sv='Storlek' }
        'Längd' = @{ en='Duration'; es='Duración'; sv='Längd' }
        'Ändrad' = @{ en='Modified'; es='Modificado'; sv='Ändrad' }
        'Skapad' = @{ en='Created'; es='Creado'; sv='Skapad' }
        'Läsfel' = @{ en='Read error'; es='Error de lectura'; sv='Läsfel' }
        'Innehåller' = @{ en='Contains'; es='Contiene'; sv='Innehåller' }
        'Innehåller inte' = @{ en='Does not contain'; es='No contiene'; sv='Innehåller inte' }
        'Börjar med' = @{ en='Starts with'; es='Empieza por'; sv='Börjar med' }
        'Är exakt' = @{ en='Is exactly'; es='Es exactamente'; sv='Är exakt' }
        'Större än' = @{ en='Greater than'; es='Mayor que'; sv='Större än' }
        'Mindre än' = @{ en='Less than'; es='Menor que'; sv='Mindre än' }
        'Nyare än' = @{ en='Newer than'; es='Posterior a'; sv='Nyare än' }
        'Äldre än' = @{ en='Older than'; es='Anterior a'; sv='Äldre än' }
    }
}
