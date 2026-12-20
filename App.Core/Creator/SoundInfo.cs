namespace App.Core
{
    //Jeden dźwięk z katalogu - opis dla kreatora map
    //required: brak pola w JSON = błąd (inaczej brakująca rola po cichu dałaby Landmark)
    public class SoundInfo
    {
        public required string File { get; set; } //sama nazwa pliku, np. "fontanna.wav"
        public required string Name { get; set; } //nazwa po polsku, np. "Fontanna"
        public required SoundRole Role { get; set; }
        public required string Category { get; set; } //np. "Zewnątrz"
        public required string Description { get; set; } //ciągłość; głośność; kontekst
        public SoundRange Range { get; set; } = SoundPropagation.DefaultRange; //zasięg (dla tła bez znaczenia)
    }
}
