namespace SmallSteps.Console.ConsoleUI;

using System;
using System.IO;

internal static class ConsoleScreen
{
    public static void Clear() =>
        Clear(Console.Clear, () => Console.SetCursorPosition(0, 0), Console.Write);

    internal static void Clear(
        Action clearConsole,
        Action setCursorPosition,
        Action<string> write)
    {
        try
        {
            clearConsole();
        }
        catch (IOException)
        {
        }

        write("\u001b[H\u001b[2J\u001b[3J");

        try
        {
            setCursorPosition();
        }
        catch (IOException)
        {
        }
    }
}
