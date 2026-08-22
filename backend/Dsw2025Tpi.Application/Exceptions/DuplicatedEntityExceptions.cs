using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Dsw2025Tpi.Application.Exceptions
{
    public class DuplicatedEntityException : ApplicationException
    {
        public int Code { get; }

        public DuplicatedEntityException(string message, int code) : base(message)
        {
            Code = code;
        }
    }

}
