using System;
using System.Collections.Generic;
using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Capital letters as single strokes, the way neon glass tubes are bent (no outline, no fill), for
    /// <see cref="NeonOutlineMesh.BuildStrokes"/>. A to Z and spaces only; x right, y up.
    /// </summary>
    public static class NeonLetters
    {
        // In letter heights.
        const float Width = 0.48f;
        const float Gap = 0.24f;
        const float SpaceAdvance = 0.3f;

        // x and y from 0 to 1 in the letter's box; a stroke that ends where it starts is a closed loop.
        static readonly Dictionary<char, string[]> Shapes = new()
        {
            ['A'] = new[] { "0,0 .5,1 1,0", ".18,.36 .82,.36" },
            ['B'] = new[] { "0,.52 0,1 .7,1 .95,.87 .95,.65 .7,.52 0,.52 0,0 .75,0 1,.13 1,.39 .7,.52" },
            ['C'] = new[] { "1,.85 .7,1 .3,1 0,.8 0,.2 .3,0 .7,0 1,.15" },
            ['D'] = new[] { "0,0 0,1 .6,1 1,.78 1,.22 .6,0 0,0" },
            ['E'] = new[] { "1,1 0,1 0,0 1,0", "0,.52 .85,.52" },
            ['F'] = new[] { "1,1 0,1 0,0", "0,.52 .85,.52" },
            ['G'] = new[] { "1,.85 .7,1 .3,1 0,.8 0,.2 .3,0 .7,0 1,.2 1,.48 .55,.48" },
            ['H'] = new[] { "0,0 0,1", "1,0 1,1", "0,.52 1,.52" },
            ['I'] = new[] { "0,0 0,1" },
            ['J'] = new[] { "1,1 1,.2 .7,0 .3,0 0,.2" },
            ['K'] = new[] { "0,0 0,1", "1,1 0,.45", ".25,.59 1,0" },
            ['L'] = new[] { "0,1 0,0 1,0" },
            ['M'] = new[] { "0,0 0,1 .5,.35 1,1 1,0" },
            ['N'] = new[] { "0,0 0,1 1,0 1,1" },
            ['O'] = new[] { "0,.5 0,.8 .3,1 .7,1 1,.8 1,.2 .7,0 .3,0 0,.2 0,.5" },
            ['P'] = new[] { "0,0 0,1 .7,1 1,.87 1,.6 .7,.47 0,.47" },
            ['Q'] = new[] { "0,.5 0,.8 .3,1 .7,1 1,.8 1,.2 .7,0 .3,0 0,.2 0,.5", ".62,.25 1,-.05" },
            ['R'] = new[] { "0,0 0,1 .7,1 1,.87 1,.6 .7,.47 0,.47", ".5,.47 1,0" },
            ['S'] = new[] { "1,.85 .7,1 .3,1 0,.87 0,.65 .3,.52 .7,.52 1,.39 1,.13 .7,0 .3,0 0,.15" },
            ['T'] = new[] { "0,1 1,1", ".5,1 .5,0" },
            ['U'] = new[] { "0,1 0,.2 .3,0 .7,0 1,.2 1,1" },
            ['V'] = new[] { "0,1 .5,0 1,1" },
            ['W'] = new[] { "0,1 .25,0 .5,.7 .75,0 1,1" },
            ['X'] = new[] { "0,0 1,1", "0,1 1,0" },
            ['Y'] = new[] { "0,1 .5,.5 1,1", ".5,.5 .5,0" },
            ['Z'] = new[] { "0,1 1,1 0,0 1,0" },
        };

        /// <summary>Strokes of <paramref name="text"/> on one line, <paramref name="height"/> tall, centred on the origin.</summary>
        public static List<List<Vector2>> Layout(string text, float height)
        {
            var strokes = new List<List<Vector2>>();
            float x = 0f, end = 0f;
            foreach (char c in text)
            {
                if (c == ' ')
                {
                    x += SpaceAdvance;
                    continue;
                }
                if (!Shapes.TryGetValue(c, out var shape))
                    throw new ArgumentException($"No neon letter for '{c}'.", nameof(text));
                float width = c == 'I' ? 0f : c is 'M' or 'W' ? Width * 1.3f : Width;
                foreach (var stroke in shape)
                {
                    var points = new List<Vector2>();
                    foreach (var pair in stroke.Split(' '))
                    {
                        var xy = pair.Split(',');
                        points.Add(new Vector2(x + Parse(xy[0]) * width, Parse(xy[1]) - 0.5f));
                    }
                    strokes.Add(points);
                }
                end = x + width;
                x = end + Gap;
            }
            foreach (var stroke in strokes)
                for (int i = 0; i < stroke.Count; i++)
                    stroke[i] = new Vector2(stroke[i].x - end * 0.5f, stroke[i].y) * height;
            return strokes;
        }

        static float Parse(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}
