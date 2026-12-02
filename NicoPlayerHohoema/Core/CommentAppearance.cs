using System;
using System.Collections.Generic;
namespace NiconicoDiagnostics.Core
{
    public static class CommentAppearance
    {
        public static uint ResolveColor(IEnumerable<string> commands)
        {
            uint color = 0xFFFFFFFF;
            foreach (var command in commands ?? new string[0])
            {
                switch (command)
                {
                    case "white": color = 0xFFFFFFFF; break;
                    case "black": color = 0xFF000000; break;
                    case "red": color = 0xFFFF0000; break;
                    case "blue": color = 0xFF0000FF; break;
                    case "green": color = 0xFF00FF00; break;
                    case "yellow": color = 0xFFFFFF00; break;
                    case "cyan": color = 0xFF00FFFF; break;
                    case "pink": color = 0xFFFF8080; break;
                    case "orange": color = 0xFFFFC000; break;
                    case "purple": color = 0xFFC000FF; break;
                }
                uint rgb;
                if (command != null && command.Length == 7 && command[0] == '#' &&
                    uint.TryParse(command.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out rgb))
                    color = 0xFF000000 | rgb;
            }
            return color;
        }
        public static double ReferenceHeight(double width, double height, double aspectRatio)
        {
            return Math.Min(width, height) / (aspectRatio > 0 ? aspectRatio : 16.0 / 9);
        }
    }
}
