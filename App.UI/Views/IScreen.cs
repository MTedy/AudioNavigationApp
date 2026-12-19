using Avalonia.Input;

namespace App.UI;

//Widok pokazywany w oknie (gra, później menu): dostaje klawisze od okna
public interface IScreen
{
    void HandleKeyDown(KeyEventArgs e);
    void HandleKeyUp(KeyEventArgs e);

    //zapomnienie wciśniętych klawiszy (utrata fokusu okna, zmiana widoku)
    void ResetInput();
}
