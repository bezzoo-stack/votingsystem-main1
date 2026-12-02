using System;

namespace STIVotingSystem.Tools
{
    // Development tool only: prints a PBKDF2 hash for a given plaintext password.
    internal static class DevSeedHashGen
    {
        private static int Main(string[] args)
        {
            if (args == null || args.Length != 1)
            {
                Console.Error.WriteLine("Usage: DevSeedHashGen <plaintext-password>");
                return 1;
            }
            Console.WriteLine(Classes.PasswordHelper.HashPassword(args[0]));
            return 0;
        }
    }
}