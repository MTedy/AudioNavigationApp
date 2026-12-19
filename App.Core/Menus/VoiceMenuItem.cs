namespace App.Core
{
    //Pozycja menu: tekst do przeczytania i polecenie (MapPath tylko dla StartMap, Setting tylko dla pozycji ustawień)
    public record VoiceMenuItem(string Text, MenuCommand Command, string? MapPath = null, SettingKind? Setting = null);
}
