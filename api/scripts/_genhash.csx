using System;
using Microsoft.AspNetCore.Identity;

class Program {
    static void Main(string[] args) {
        var hasher = new PasswordHasher<object>();
        var hash = hasher.HashPassword(null!, "Admin@1234");
        Console.WriteLine(hash);
    }
}
