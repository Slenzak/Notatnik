using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KlientNotatki.Models
{
    internal class NoteModel
    {
        public string filename { get; set; }
        public string? text { get; set; }
        public string created { get; set; }
        public bool encrypted { get; set; } = false;
        public string[]? tags { get; set; }
        public int version { get; set; }
    }
}
