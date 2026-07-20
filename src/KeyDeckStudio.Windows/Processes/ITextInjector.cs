namespace KeyDeckStudio.Windows.Processes;

internal interface ITextInjector
{
    bool Insert(string text, bool erasePreviousCharacter);
}
