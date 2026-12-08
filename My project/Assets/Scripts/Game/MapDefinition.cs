using System;
using System.Collections.Generic;

namespace Heist
{
    /// A map as ASCII art. File format (Assets/Maps/<id>.map.txt):
    ///   id: workshop
    ///   name: Santa's Workshop
    ///   floor: wood_floor
    ///   desc: one line
    ///   ---
    ///   <60 columns x 34 rows of legend characters, see MapBuilder.Legend>
    public class MapDefinition
    {
        public string mapId, displayName, description, defaultFloor = "snow";
        public string[] rows;

        public static MapDefinition Parse(string text)
        {
            var d = new MapDefinition();
            var lines = text.Replace("\r", "").Split('\n');
            var body = new List<string>();
            bool inBody = false;
            foreach (var line in lines)
            {
                if (!inBody)
                {
                    if (line.Trim() == "---") { inBody = true; continue; }
                    int c = line.IndexOf(':');
                    if (c < 0) continue;
                    string key = line.Substring(0, c).Trim(), val = line.Substring(c + 1).Trim();
                    switch (key)
                    {
                        case "id": d.mapId = val; break;
                        case "name": d.displayName = val; break;
                        case "floor": d.defaultFloor = val; break;
                        case "desc": d.description = val; break;
                    }
                }
                else if (line.Length > 0) body.Add(line);
            }
            d.rows = body.ToArray();
            if (string.IsNullOrEmpty(d.mapId)) throw new Exception("map file has no id:");
            return d;
        }
    }
}
