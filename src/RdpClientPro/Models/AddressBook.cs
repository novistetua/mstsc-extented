using System.Collections.Generic;

namespace RdpClientPro.Models
{
    public class AddressBook
    {
        public int Version { get; set; } = 1;

        public List<ConnectionEntry> Connections { get; set; } = new List<ConnectionEntry>();
    }
}
