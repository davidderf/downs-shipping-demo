namespace Downs.SignIn.Handlers;

/// <summary>
/// Lets one password at a time be checked for a username, whether or not the account exists. Many
/// guesses at once would otherwise take longer for a real account than for an unknown username, and
/// so show which usernames exist.
/// </summary>
internal sealed class PasswordCheckQueue
{
    /// <summary>
    /// Enough for someone who selects the button twice. All of them together must take less than
    /// the minimum time for a refusal.
    /// </summary>
    private const int MaxPlaces = 3;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Line> _lines = new(StringComparer.OrdinalIgnoreCase);

    /// <returns>Null when the line for this username is full.</returns>
    public Place? TryJoin(string? username)
    {
        var name = username?.Trim() ?? "";
        lock (_lock)
        {
            if (!_lines.TryGetValue(name, out var line))
            {
                line = new Line();
                _lines.Add(name, line);
            }

            if (line.PlaceCount == MaxPlaces)
            {
                return null;
            }

            line.PlaceCount++;
            return new Place(this, name, line);
        }
    }

    private void Leave(string name, Line line)
    {
        lock (_lock)
        {
            line.PlaceCount--;
            if (line.PlaceCount == 0)
            {
                _lines.Remove(name);
            }
        }
    }

    internal sealed class Line
    {
        public int PlaceCount { get; set; }

        public SemaphoreSlim Turn { get; } = new(1);
    }

    /// <summary>A place in the line. Dispose it to let the next one go.</summary>
    internal sealed class Place(PasswordCheckQueue queue, string name, Line line) : IDisposable
    {
        private bool _hasTurn;
        private bool _hasLeft;

        public async Task WaitForTurnAsync()
        {
            await line.Turn.WaitAsync();
            _hasTurn = true;
        }

        public void Dispose()
        {
            if (_hasLeft)
            {
                return;
            }

            _hasLeft = true;
            queue.Leave(name, line);
            if (_hasTurn)
            {
                line.Turn.Release();
            }
        }
    }
}
