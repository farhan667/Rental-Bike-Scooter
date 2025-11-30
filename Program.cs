
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RideRental
{
    // --- Interfaces ---

    public interface IRentable
    {
        string Id { get; }
        string Name { get; }
        decimal RatePerHour { get; }       // Base rate per hour
        decimal? Deposit { get; }          // Optional deposit requirement
        bool RequiresHelmet { get; }

        /// <summary>
        /// Calculates price based on duration; implementors can define unique rules.
        /// </summary>
        decimal CalculatePrice(TimeSpan duration);
    }

    public interface IPaymentProcessor
    {
        string Name { get; }
        PaymentResult Process(decimal amount, IDictionary<string, string>? metadata = null);
    }

    // --- Domain Models ---

    public class PaymentResult
    {
        public bool Success { get; }
        public string? AuthorizationCode { get; }
        public string Message { get; }

        public PaymentResult(bool success, string? authorizationCode, string message)
        {
            Success = success;
            AuthorizationCode = authorizationCode;
            Message = message;
        }
    }

    public abstract class VehicleBase : IRentable
    {
        public string Id { get; }
        public string Name { get; }
        public decimal RatePerHour { get; protected set; }
        public decimal? Deposit { get; protected set; }
        public bool RequiresHelmet { get; protected set; }

        protected VehicleBase(string id, string name, decimal ratePerHour, decimal? deposit, bool requiresHelmet)
        {
            Id = id;
            Name = name;
            RatePerHour = ratePerHour;
            Deposit = deposit;
            RequiresHelmet = requiresHelmet;
        }

        protected static decimal RoundToTwo(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        public abstract decimal CalculatePrice(TimeSpan duration);
    }

    public class Bicycle : VehicleBase
    {
        public bool HasGears { get; }

        public Bicycle(string id, string name, decimal ratePerHour, bool hasGears)
            : base(id, name, ratePerHour, deposit: null, requiresHelmet: true)
        {
            HasGears = hasGears;
        }

        /// <summary>
        /// Pricing: ceil to nearest hour * rate. If has gears, +10% premium.
        /// </summary>
        public override decimal CalculatePrice(TimeSpan duration)
        {
            var hours = (decimal)Math.Ceiling(duration.TotalHours);
            var basePrice = hours * RatePerHour;
            if (HasGears)
            {
                basePrice *= 1.10m; // 10% premium for geared bikes
            }
            return RoundToTwo(basePrice);
        }
    }

    public class Scooter : VehicleBase
    {
        public bool IsElectric { get; }

        public Scooter(string id, string name, decimal ratePerHour, bool isElectric, decimal deposit)
            : base(id, name, ratePerHour, deposit: deposit, requiresHelmet: true)
        {
            IsElectric = isElectric;
        }

        /// <summary>
        /// Pricing: ceil hours * rate. If electric, add RM 5 battery maintenance fee.
        /// </summary>
        public override decimal CalculatePrice(TimeSpan duration)
        {
            var hours = (decimal)Math.Ceiling(duration.TotalHours);
            var basePrice = hours * RatePerHour;
            if (IsElectric)
            {
                basePrice += 5.00m; // flat battery maintenance fee
            }
            return RoundToTwo(basePrice);
        }
    }

    // --- Payment Implementations ---

    public class CardPaymentProcessor : IPaymentProcessor
    {
        public string Name => "Credit/Debit Card";

        public PaymentResult Process(decimal amount, IDictionary<string, string>? metadata = null)
        {
            // Simulate validation (card number length, expiry, etc.)
            // For learning, we just approve amounts < RM 1000; else decline.
            if (amount <= 0)
                return new PaymentResult(false, null, "Invalid amount.");

            if (amount > 1000m)
                return new PaymentResult(false, null, "Amount exceeds limit for demo processor.");

            var auth = $"CARD-{DateTime.UtcNow.Ticks % 100000}";
            return new PaymentResult(true, auth, $"Payment of RM {amount:F2} authorized.");
        }
    }

    public class EWalletPaymentProcessor : IPaymentProcessor
    {
        public string Name => "E-Wallet";

        public PaymentResult Process(decimal amount, IDictionary<string, string>? metadata = null)
        {
            // Simulate wallet balance check via a magic "balance" in metadata
            var balanceStr = metadata != null && metadata.TryGetValue("walletBalance", out var b) ? b : "50.00";
            decimal balance = decimal.TryParse(balanceStr, NumberStyles.Number, CultureInfo.InvariantCulture, out var bal)
                ? bal : 50.00m;

            if (amount <= 0)
                return new PaymentResult(false, null, "Invalid amount.");

            if (balance < amount)
                return new PaymentResult(false, null, "Insufficient wallet balance.");

            var auth = $"EWL-{DateTime.UtcNow.Ticks % 100000}";
            return new PaymentResult(true, auth, $"E-Wallet charge RM {amount:F2} successful.");
        }
    }

    // --- Services ---

    public class Inventory
    {
        private readonly List<IRentable> _items = new();

        public Inventory()
        {
            // Seed sample inventory
            _items.Add(new Bicycle("B-101", "City Bicycle", ratePerHour: 8.0m, hasGears: false));
            _items.Add(new Bicycle("B-202", "Mountain Bike (Gears)", ratePerHour: 12.0m, hasGears: true));

            _items.Add(new Scooter("S-301", "Kick Scooter", ratePerHour: 10.0m, isElectric: false, deposit: 30.0m));
            _items.Add(new Scooter("S-404", "Electric Scooter", ratePerHour: 15.0m, isElectric: true, deposit: 50.0m));
        }

        public IReadOnlyList<IRentable> All() => _items.AsReadOnly();
        public IRentable? FindById(string id) => _items.Find(i => i.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    public class RentalService
    {
        public (decimal itemPrice, decimal deposit, decimal total) Quote(IRentable item, TimeSpan duration) //method returning three values
        {
            var price = item.CalculatePrice(duration);
            var deposit = item.Deposit ?? 0m;
            var total = price + deposit;
            return (price, deposit, total);
        }

        public PaymentResult Checkout(IRentable item, TimeSpan duration, IPaymentProcessor processor, IDictionary<string, string>? metadata = null)
        {
            var (_, _, total) = Quote(item, duration);
            return processor.Process(total, metadata);
        }
    }

    // --- Helpers for Console UI ---

    public static class ConsoleUI
    {
        public static void WriteHeader(string title)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("==================================================");
            Console.WriteLine($" {title}");
            Console.WriteLine("==================================================");
            Console.ResetColor();
        }

        public static int PromptInt(string prompt, int min, int max)
        {
            while (true)
            {
                Console.Write($"{prompt} [{min}-{max}]: ");
                var input = Console.ReadLine();
                if (int.TryParse(input, out int value) && value >= min && value <= max)
                    return value;

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Invalid input. Try again.");
                Console.ResetColor();
            }
        }

        public static TimeSpan PromptDuration()
        {
            Console.Write("Enter duration in hours (can be decimal, e.g., 1.5): ");
            var input = Console.ReadLine();
            if (decimal.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var hours) && hours > 0)
            {
                return TimeSpan.FromHours((double)hours);
            }
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Invalid duration. Defaulting to 1 hour.");
            Console.ResetColor();
            return TimeSpan.FromHours(1);
        }

        public static IDictionary<string, string> PromptPaymentMetadata(IPaymentProcessor processor)
        {
            var meta = new Dictionary<string, string>();
            if (processor is CardPaymentProcessor)
            {
                Console.Write("Enter card number (dummy, 12-19 digits): ");
                meta["cardNumber"] = Console.ReadLine() ?? "4111111111111111";
                Console.Write("Enter expiry (MM/YY): ");
                meta["expiry"] = Console.ReadLine() ?? "12/30";
                Console.Write("Enter CVV: ");
                meta["cvv"] = Console.ReadLine() ?? "123";
            }
            else if (processor is EWalletPaymentProcessor)
            {
                Console.Write("Enter wallet balance to simulate (e.g., 100.00): ");
                meta["walletBalance"] = Console.ReadLine() ?? "50.00";
            }
            return meta;
        }

        public static void ShowQuote(IRentable item, TimeSpan duration, (decimal itemPrice, decimal deposit, decimal total) quote)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Item: {item.Name} (ID: {item.Id})");
            Console.WriteLine($"Duration: {duration.TotalHours:F2} hrs");
            Console.WriteLine($"Requires Helmet: {(item.RequiresHelmet ? "Yes" : "No")}");
            Console.WriteLine($"Rate/Hour: RM {item.RatePerHour:F2}");
            if (item is Scooter s)
                Console.WriteLine($"Type: {(s.IsElectric ? "Electric Scooter" : "Kick Scooter")}");
            if (item is Bicycle b)
                Console.WriteLine($"Gears: {(b.HasGears ? "Yes" : "No")}");

            Console.WriteLine("----------------------------------------------");
            Console.WriteLine($"Rental Price: RM {quote.itemPrice:F2}");
            Console.WriteLine($"Deposit:      RM {quote.deposit:F2}");
            Console.WriteLine($"TOTAL:        RM {quote.total:F2}");
            Console.WriteLine("----------------------------------------------");
            Console.ResetColor();
        }

        public static void ShowPaymentResult(PaymentResult result)
        {
            Console.WriteLine();
            if (result.Success)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"✅ {result.Message}");
                Console.WriteLine($"Authorization Code: {result.AuthorizationCode}");
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"❌ Payment Failed: {result.Message}");
            }
            Console.ResetColor();
        }
    }

    // --- Program (Console UI Flow) ---

    class Program
    {
        static void Main()
        {
            var inventory = new Inventory();
            var rentalService = new RentalService();

            while (true)
            {
                ConsoleUI.WriteHeader("RideRental - Bicycle & Scooter Rentals (OOP + Interfaces)");

                var items = inventory.All();

                Console.WriteLine("Available Items:");
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    Console.WriteLine($"{i + 1}. [{item.Id}] {item.Name} - RM {item.RatePerHour:F2}/hr{(item.Deposit.HasValue ? $" + Deposit RM {item.Deposit.Value:F2}" : "")}");
                }

                Console.WriteLine();
                int index = ConsoleUI.PromptInt("Select an item by number", 1, items.Count) - 1;
                var selected = items[index];

                var duration = ConsoleUI.PromptDuration();
                var quote = rentalService.Quote(selected, duration);
                ConsoleUI.ShowQuote(selected, duration, quote);

                Console.WriteLine();
                Console.WriteLine("Payment Methods:");
                var processors = new List<IPaymentProcessor>
                {
                    new CardPaymentProcessor(),
                    new EWalletPaymentProcessor()
                };
                for (int i = 0; i < processors.Count; i++)
                {
                    Console.WriteLine($"{i + 1}. {processors[i].Name}");
                }

                int pmIndex = ConsoleUI.PromptInt("Choose payment method", 1, processors.Count) - 1;
                var processor = processors[pmIndex];
                var metadata = ConsoleUI.PromptPaymentMetadata(processor);

                var paymentResult = rentalService.Checkout(selected, duration, processor, metadata);
                ConsoleUI.ShowPaymentResult(paymentResult);

                Console.WriteLine();
                Console.Write("Rent another item? (y/n): ");
                var again = Console.ReadLine()?.Trim().ToLowerInvariant();
                if (again != "y")
                    break;

                Console.Clear();
            }

            Console.WriteLine("Thanks for using RideRental!");
        }
    }
}
