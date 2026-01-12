using System;
using System.Collections.Generic;
using System.Text;

namespace Cadr.ConfluenceClient.Models
{
    public class AnchorTemplate
    {     
        public const string MacroEnd = $"</ac:parameter></ac:structured-macro>";
        public const int MacroStartLenght = 136;
        public string In { get; set; }
        public string Out { get; set; }
    }
}
