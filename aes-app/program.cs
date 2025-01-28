using CryptographyLibrary;

class Program
{
    static void Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("This application is supported only on Windows.");
            return;
        }

        Console.WriteLine("AES Encryption/Decryption Console App");
        Console.WriteLine("========================================");
        Console.WriteLine("Follow the instructions to encrypt/decrypt data using AES.");
        Console.WriteLine("1. Encrypt Data");
        Console.WriteLine("2. Decrypt Data");
        Console.WriteLine("3. Exit");
        Console.WriteLine("========================================");

        while (true)
        {
            Console.Write("Choose an option: ");
            string? choice = Console.ReadLine();

            if (choice == null)
            {
                Console.WriteLine("Invalid input. Please try again.");
                continue;
            }

            switch (choice)
            {
                case "1":
                    EncryptData();
                    break;

                case "2":
                    DecryptData();
                    break;

                case "3":
                    Console.WriteLine("Exiting...");
                    return;

                default:
                    Console.WriteLine("Invalid option. Please try again.");
                    break;
            }
        }
    }

    static void EncryptData()
    {
        Console.Write("Enter the data to encrypt: ");
        string? plaintext = Console.ReadLine();

        if (string.IsNullOrEmpty(plaintext))
        {
            Console.WriteLine("Input cannot be empty. Please try again.");
            return;
        }

        try
        {
            string encryptedText = AesWrapper.EncryptPlainText(plaintext);
            Console.WriteLine($"Encrypted Data (Base64): {encryptedText}");

            // Save the encrypted data to a file
            File.WriteAllText("encrypted_data.txt", encryptedText);
            Console.WriteLine("Encrypted data saved to 'encrypted_data.txt'.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during encryption: {ex.Message}");
        }
    }

    static void DecryptData()
    {
        Console.Write("Enter the encrypted data (Base64): ");
        string? encryptedText = Console.ReadLine();

        if (string.IsNullOrEmpty(encryptedText))
        {
            Console.WriteLine("Input cannot be empty. Please try again.");
            return;
        }

        try
        {
            string decryptedText = AesWrapper.DecryptPlainText(encryptedText);
            Console.WriteLine($"Decrypted Data: {decryptedText}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during decryption: {ex.Message}");
        }
    }
}