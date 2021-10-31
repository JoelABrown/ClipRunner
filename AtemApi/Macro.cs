using System;
using System.Collections.Generic;
using System.Text;

namespace Mooseware.ClipRunner.AtemApi
{
    public class Macro
    {
        public uint Index { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }

        public Macro()
        {

        }

        public Macro(uint index, string name, string description)
        {
            Index = index;
            Name = name;
            Description = description;
        }

        public override string ToString()
        {
            return Name;
        }
    }
}
