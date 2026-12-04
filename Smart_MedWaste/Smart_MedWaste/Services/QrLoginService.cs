using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace Smart_MedWaste.Services
{
    public enum QrLoginStatus
    {
        Pending,
        Approved,
        Expired
    }

    // Id goes inside the QR code. Secret stays in the browser that shows the QR.
    public record QrLoginSession(string Id, string Secret);

    public interface IQrLoginService
    {
        QrLoginSession Create();
        QrLoginStatus GetStatus(string id, string secret);
        bool Approve(string id, string userId);
        string? Consume(string id, string secret);
    }

    // Keeps pending QR logins in memory for 2 minutes (no database, no migration).
    // They are lost if the app restarts, which is fine for such a short-lived code.
    public class QrLoginService(IMemoryCache cache) : IQrLoginService
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
        private readonly IMemoryCache _cache = cache;
        private readonly object _lock = new();

        private sealed class Entry(string secret)
        {
            public string Secret { get; } = secret;
            public string? UserId { get; set; }
        }

        private static string Key(string id) => "qr-login:" + id;

        private static string NewToken() =>
            Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        private static bool SecretMatches(string expected, string given)
        {
            var a = System.Text.Encoding.UTF8.GetBytes(expected);
            var b = System.Text.Encoding.UTF8.GetBytes(given ?? string.Empty);
            return CryptographicOperations.FixedTimeEquals(a, b);
        }

        public QrLoginSession Create()
        {
            var session = new QrLoginSession(NewToken(), NewToken());
            _cache.Set(Key(session.Id), new Entry(session.Secret), Lifetime);
            return session;
        }

        public QrLoginStatus GetStatus(string id, string secret)
        {
            lock(_lock)
            {
                if(string.IsNullOrEmpty(id) || !_cache.TryGetValue(Key(id), out Entry? entry) || entry == null)
                    return QrLoginStatus.Expired;
                if(!SecretMatches(entry.Secret, secret))
                    return QrLoginStatus.Expired;
                return entry.UserId == null ? QrLoginStatus.Pending : QrLoginStatus.Approved;
            }
        }

        // Called from the phone, by a user who is already signed in.
        public bool Approve(string id, string userId)
        {
            lock(_lock)
            {
                if(string.IsNullOrEmpty(id) || string.IsNullOrEmpty(userId))
                    return false;
                if(!_cache.TryGetValue(Key(id), out Entry? entry) || entry == null)
                    return false;
                if(entry.UserId != null)
                    return false;
                entry.UserId = userId;
                return true;
            }
        }

        // Called once by the browser that showed the QR. Returns the user id and removes the code.
        public string? Consume(string id, string secret)
        {
            lock(_lock)
            {
                if(string.IsNullOrEmpty(id) || !_cache.TryGetValue(Key(id), out Entry? entry) || entry == null)
                    return null;
                if(!SecretMatches(entry.Secret, secret) || entry.UserId == null)
                    return null;
                _cache.Remove(Key(id));
                return entry.UserId;
            }
        }
    }
}
