using System.Globalization;
using System.Windows.Data;

namespace MyLibrary.Shell;

// Translate only known field and rule keys. The selected item remains the original string.
internal sealed class UiLabels : IMultiValueConverter,IValueConverter
{
    public static UiLabels Instance { get; }=new();
    public static string Label(string key)=>key switch {
        "OCH"=>UiText.Current["JoinAnd"],
        "ELLER"=>UiText.Current["JoinOr"],
        "INTE"=>UiText.Current["JoinNot"],
        "Alla vanliga"=>UiText.Current["CommonFields"],
        "Filnamn"=>UiText.Current["FileName"],
        "Artist"=>UiText.Current["Artist"],
        "Titel"=>UiText.Current["Title"],
        "Album"=>UiText.Current["Album"],
        "Albumartist"=>UiText.Current["AlbumArtist"],
        "Kommentar"=>UiText.Current["Comment"],
        "År"=>UiText.Current["Year"],
        "Genre"=>UiText.Current["Genre"],
        "Spårnummer"=>UiText.Current["TrackNumber"],
        "Disknummer"=>UiText.Current["DiscNumber"],
        "Kompositör"=>UiText.Current["Composer"],
        "BPM"=>UiText.Current["BPM"],
        "Key"=>UiText.Current["Key"],
        "Energi"=>UiText.Current["Energy"],
        "Sökväg"=>UiText.Current["Path"],
        "Storlek"=>UiText.Current["Size"],
        "Längd"=>UiText.Current["Duration"],
        "Ändrad"=>UiText.Current["Modified"],
        "Skapad"=>UiText.Current["Created"],
        "Läsfel"=>UiText.Current["ReadError"],
        "Innehåller"=>UiText.Current["Contains"],
        "Innehåller inte"=>UiText.Current["DoesNotContain"],
        "Börjar med"=>UiText.Current["StartsWith"],
        "Är exakt"=>UiText.Current["IsExactly"],
        "Större än"=>UiText.Current["GreaterThan"],
        "Mindre än"=>UiText.Current["LessThan"],
        "Nyare än"=>UiText.Current["NewerThan"],
        "Äldre än"=>UiText.Current["OlderThan"],
        "Dublettgrupp"=>UiText.Current["DuplicateGroup"],
        "Mix-stil"=>UiText.Current["MixStyle"],
        "BPM-skillnad"=>UiText.Current["BPMDifference"],
        "Energiskillnad"=>UiText.Current["EnergyDifference"],
        "Död länk"=>UiText.Current["BrokenLink"],
        "Markering"=>UiText.Current["Selection"],
        "Mappsökväg"=>UiText.Current["DirectoryPath"],
        "Filstorlek"=>UiText.Current["FileSize"],
        "Skapandedatum"=>UiText.Current["CreationDate"],
        "Ändringsdatum"=>UiText.Current["ModificationDate"],
        "Lägre kvalitet"=>UiText.Current["LowerQuality"],
        "Bättre kvalitet"=>UiText.Current["HigherQuality"],
        "Byte"=>UiText.Current["Bytes"],
        "Utförd"=>UiText.Current["Completed"],
        "Ångrad"=>UiText.Current["Undone"],
        "Delvis ångrad"=>UiText.Current["PartiallyUndone"],
        "Anmärkning"=>UiText.Current["Note"],
        "Spellista"=>UiText.Current["Playlist"],
        "Nr"=>UiText.Current["NoText"],
        "Ignorera"=>UiText.Current["Ignore"],
        "Mallen är tom."=>UiText.Current["TheTemplateIsEmpty"],
        "Lägg till minst ett taggfält."=>UiText.Current["AddAtLeastOneTagField"],
        "Oförändrad."=>UiText.Current["Unchanged"],
        "WAV-filer har inga taggar att skriva."=>UiText.Current["WAVFilesHaveNoWritableTags"],
        "Filen har ett läsfel och saknas i indexet."=>UiText.Current["ReadErrorTheFileIsMissingFromTheIndex"],
        "Filen är skrivskyddad."=>UiText.Current["TheFileIsReadOnly"],
        "Filnamnet följer inte mallen."=>UiText.Current["FileNameDoesNotMatchTheTemplate"],
        "Tvetydig: filnamnet kan delas på flera sätt enligt mallen."=>UiText.Current["TheTemplateMatchesTheFileNameInSeveralWa"],
        "Mappdelarna . och .. är inte tillåtna i mallen."=>UiText.Current["FoldersAndAreNotAllowedInTemplates"],
        "Filen finns inte."=>UiText.Current["FileNotFound"],
        "Perfekt match"=>UiText.Current["PerfectMatch"],
        "Relativ dur/moll"=>UiText.Current["RelativeMajorMinor"],
        "Ett steg ned"=>UiText.Current["OneStepDown"],
        "Ett steg upp"=>UiText.Current["OneStepUp"],
        "Fil"=>UiText.Current["File"],
        "Mapp"=>UiText.Current["Folder"],
        "Ångra"=>UiText.Current["Undo"],
        "Gör om"=>UiText.Current["Redo"],
        "Döp om filer från taggar"=>UiText.Current["RenameFilesFromTagsText"],
        "Läs taggar från filnamn"=>UiText.Current["ReadTagsFromFileNamesText"],
        "Mallen har en tom del. Ta bort extra \\ i början, i slutet eller i följd."=>UiText.Current["EmptyPart"],
        "Mallen gav inget namn, så originalnamnet användes."=>UiText.Current["OriginalName"],
        "Reserverat Windows-namn fick _ framför."=>UiText.Current["WindowsName"],
        "Ange ett positivt heltal."=>UiText.Current["EnterAPositiveInteger"],
        "Mallen gav inget namn och originalnamnet är inte heller giltigt."=>UiText.Current["TheTemplateProducedNoNameAndTheOriginalN"],
        "Ljudenheten används redan."=>UiText.Current["TheAudioDeviceIsInUse"],
        "No track is loaded."=>UiText.Current["NoTrackIsLoaded"],
        _=>key
    };

    // Core returns Swedish diagnostics. Only match complete messages, keeping inserted paths and values intact.
    static readonly (string Prefix,string Suffix,string Key)[] IssueFormats=[
        ("Filen finns inte i indexet: ","","IssueMissingTrack"),
        ("Ogiltigt värde för ",".","IssueInvalidValue"),
        ("Filen saknar en direkt länk i mappen. Välj mappen där länken ligger: ","","IssueMissingLink"),
        ("Ogiltig jämförelse för ",".","IssueInvalidMode"),
        ("Okänt fält: %","%.","IssueUnknownField"),
        (""," är inte en tagg och kan inte läsas från filnamnet.","IssueNonTag"),
        ("Mappnamnet kortades till "," tecken.","IssueShortFolder"),
        ("Namnet kortades till "," tecken.","IssueShortFile"),
        ("Namnet fanns redan och fick tillägget (",").","IssueSuffix"),
        (""," saknas för undermappen.","IssueMissingFolderFields"),
        ("Undermappen blir \"","\", som inte är ett giltigt mappnamn.","IssueInvalidFolder"),
        ("Filen "," blockerar undermappen.","IssueBlockingFile"),
        ("Undermappen "," är en länk och används inte som mål.","IssueLinkedFolder"),
        ("Mappen har redan en ångerhistorik: ","","IssueHistory"),
        ("Okänd ändring: ","","IssueUnknownChange"),
        ("Filen finns inte längre i biblioteket: ","","IssueMissingSong"),
        ("Ersättningsfilen saknas eller har ändrats: ","","IssueReplacement"),
        ("Namnbytet lyckades på disken men indexet kunde inte sparas. Ny sökväg: ","","IssueRename"),
        ("Mappen finns inte: ","","IssueFolderMissing"),
        ("Mappen finns inte längre: ","","IssueFolderRemoved"),
        ("Välj en fil med ändelsen ",".","IssueChooseExtension"),
        ("Genren har ändrats: ","","IssueGenreChanged"),
        ("Filen finns inte längre i indexet: ","","IssueFileGone"),
        ("Filen finns inte: ","","IssueMissingFile"),
        ("Kunde inte läsa filen: ","","IssueRead"),
        ("Kunde inte kontrollera filen: ","","IssueCheck"),
        ("Biblioteket kan inte nås: ","","IssueOffline"),
    ];

    internal static string Diagnostic(string message)
    {
        if(message=="No track is loaded.")return Label(message);
        if(UiText.Current.CultureName=="sv-SE")return message;
        foreach(var (prefix,suffix,key) in IssueFormats){
            if(message.Length<=prefix.Length+suffix.Length || !message.StartsWith(prefix,StringComparison.Ordinal) ||
                !message.EndsWith(suffix,StringComparison.Ordinal))continue;
            var value=message[prefix.Length..^suffix.Length];
            if(key is "IssueInvalidValue" or "IssueInvalidMode" or "IssueNonTag")value=Label(value);
            if(key=="IssueMissingFolderFields")value=string.Join(", ",value.Split(", ").Select(Label));
            return UiText.Format(key,value);
        }
        return message switch {
            "Ange ett namn."=>UiText.Current["IssueNameRequired"],
            "Kan inte skapa ID3-taggen."=>UiText.Current["IssueCannotCreate"],
            "Ange ett positivt heltal eller töm fältet."=>UiText.Current["IssuePositive"],
            "Mappen innehåller undermappar."=>UiText.Current["IssueChildren"],
            "Mappen innehåller fillänkar."=>UiText.Current["IssueLinks"],
            "Välj ett ID3-fält på en indexerad MP3- eller AIF-fil."=>UiText.Current["IssueTagField"],
            "Filen saknas i indexet eller har ett läsfel."=>UiText.Current["IssueReadError"],
            "Filen eller indexet har ändrats. Läs om listan."=>UiText.Current["IssueIndexChanged"],
            "Okänt taggfält."=>UiText.Current["IssueUnknownTag"],
            "Energi ska vara ett heltal mellan 1 och 10, eller tomt."=>UiText.Current["IssueEnergy"],
            "Taggen har ändrats. Läs om listan."=>UiText.Current["IssueTagChanged"],
            "Taggen har ändrats sedan förhandsvisningen."=>UiText.Current["IssuePreviewChanged"],
            "Välj en mapp utanför det flyttade underträdet."=>UiText.Current["IssueCycle"],
            "Biblioteket eller mappen finns inte längre."=>UiText.Current["IssueFolderGone"],
            "Platshållaren saknar avslutande %."=>UiText.Current["IssuePlaceholder"],
            "Ignorera kan bara användas i Läs taggar från filnamn."=>UiText.Current["IssueIgnore"],
            "Reserverat Windows-namn på mappen fick _ framför."=>UiText.Current["IssueReservedFolder"],
            "Undermappen får inget giltigt namn."=>UiText.Current["IssueNoFolder"],
            "Målet hamnar utanför den valda målmappen."=>UiText.Current["IssueOutside"],
            "Kopian saknar kontrollsumma i äldre historik. Kopiera filen på nytt."=>UiText.Current["IssueHashMissing"],
            "Kopians innehåll stämmer inte. Filen lämnas kvar."=>UiText.Current["IssueHashMismatch"],
            "Källfilens innehåll har ändrats sedan kopieringen."=>UiText.Current["IssueSourceChanged"],
            "Mappen är inte tom."=>UiText.Current["IssueNotEmpty"],
            "Filen ligger redan i målmappen"=>UiText.Current["IssueAlreadyThere"],
            "En spellista behöver minst en låt och varje låt får förekomma en gång."=>UiText.Current["IssuePlaylist"],
            "Spellistan har tagits bort."=>UiText.Current["IssuePlaylistRemoved"],
            "Spellistan har ändrats i biblioteket. Öppna den på nytt för att fortsätta."=>UiText.Current["IssuePlaylistChanged"],
            "Cellen kan inte redigeras."=>UiText.Current["IssueCell"],
            "Markera minst en ersättningsfil."=>UiText.Current["IssueRepair"],
            "Välj giltiga matchningsfält."=>UiText.Current["IssueRepairFields"],
            "Länken har ändrats. Öppna förhandsgranskningen igen."=>UiText.Current["IssueRepairChanged"],
            "En enhet kan inte döpas om."=>UiText.Current["IssueDrive"],
            "Behåll filens ursprungliga filändelse."=>UiText.Current["IssueExtension"],
            "Källfilen kunde inte tas bort."=>UiText.Current["IssueDeleteSource"],
            "Filen ligger fortfarande kvar på sin plats."=>UiText.Current["IssueStillThere"],
            "Taggarna kunde inte verifieras."=>UiText.Current["BatchVerify"],
            "Filen har ändrats sedan dess."=>UiText.Current["IssueFileChanged"],
            "Filen har ändrats sedan den lästes. Läs om listan."=>UiText.Current["IssueFileRead"],
            "Filen har ändrats. Skanna biblioteket och granska gruppen igen."=>UiText.Current["IssueFileRescan"],
            "Filnamnet har ändrats."=>UiText.Current["IssueNameChanged"],
            "Ange den fullständiga sökvägen till en befintlig mapp."=>UiText.Current["IssueFullPath"],
            "Filen finns inte i papperskorgen."=>UiText.Current["IssueFileNotInBin"],
            "Det finns redan en fil på den ursprungliga platsen."=>UiText.Current["IssueOccupied"],
            "Ange ett giltigt Windows-namn."=>UiText.Current["IssueWindowsName"],
            "Välj minst två ID3-fält eller minst ett filfält."=>UiText.Current["IssueChooseFields"],
            "Välj en enda målgenre."=>UiText.Current["IssueGenre"],
            "Filens genre motsvarar inte förhandsvisningen."=>UiText.Current["IssueGenreMismatch"],
            "Inställningsfilen är tom."=>UiText.Current["IssueEmptySettings"],
            "Mallens text innehåller tecken som inte är tillåtna i filnamn, till exempel : / * ? \" < > |."=>UiText.Current["IssueIllegalCharacters"],
            "Filen finns inte"=>UiText.Current["FileNotFound"],
            "Filen finns inte längre."=>UiText.Current["TheFileNoLongerExists"],
            "Filen är skrivskyddad." or "Död länk" or "Ange ett positivt heltal." or "Ljudenheten används redan."=>Label(message),
            _=>message
        };
    }

    // Only the template planner's diagnostic strings enter here, never tag values or file names.
    internal static string TemplateMessage(string message)
    {
        if(message==TagFileNames.RegexTemplate.Invalid)return UiText.Current["RegexInvalid"];
        if(message==TagFileNames.RegexTemplate.Mapping)return UiText.Current["RegexMap"];
        if(message==TagFileNames.RegexTemplate.Timeout)return UiText.Current["RegexTimeout"];
        if(message is "Ogiltigt nummermönster." or "Ogiltigt nummerformat.")return UiText.Current["NumberBad"];
        if(UiText.Current.CultureName=="sv-SE")return message;
        foreach(var (_,field) in TagFileNames.TagFields.Match.Concat(TagFileNames.TagFields.All)){
            if(message==field+" saknas och utelämnades.")return UiText.Format("MissingTemplateField",Label(field));
            if(message==field+" saknas och lämnas orörd.")return UiText.Format("MissingImportField",Label(field));
            if(message==field+" finns två gånger i mallen.")return UiText.Format("RepeatedField",Label(field));
            if(message.StartsWith(field+": ",StringComparison.Ordinal))return Label(field)+": "+Diagnostic(message[(field.Length+2)..]);
            if(message.StartsWith("Skriv text mellan "+field+" och ",StringComparison.Ordinal))
                foreach(var (_,next) in TagFileNames.TagFields.Match)
                    if(message==$"Skriv text mellan {field} och {next}, så att filnamnet kan delas.")
                        return UiText.Format("SeparateFields",Label(field),Label(next));
        }
        return Diagnostic(Label(message));
    }

    internal static System.Windows.DataTemplate Template()
    {
        var label=new System.Windows.FrameworkElementFactory(typeof(System.Windows.Controls.TextBlock));
        label.SetBinding(System.Windows.Controls.TextBlock.TextProperty,new Binding{Converter=Instance});
        return new(){VisualTree=label};
    }

    public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
        =>value is string key?Label(key):"";
    public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)
        =>throw new NotSupportedException();

    public object Convert(object[] values,Type targetType,object parameter,CultureInfo culture)
        =>values[0] is string key?Label(key):"";
    public object[] ConvertBack(object value,Type[] targetTypes,object parameter,CultureInfo culture)
        =>throw new NotSupportedException();
}
