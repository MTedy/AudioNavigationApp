namespace App.Core
{
    //Kto mówi w rozmowie z LLM (adapter zamienia na nazwy konkretnego API, np. "model" w Gemini)
    public enum LlmRole
    {
        User, //my: opis mapy albo lista błędów do poprawy
        Assistant //LLM: mapa w JSON
    }

    //Jedna wiadomość rozmowy
    public record LlmMessage(LlmRole Role, string Text);
}
