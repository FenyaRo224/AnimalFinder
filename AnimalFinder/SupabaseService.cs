using Supabase;

namespace AnimalFinder.Services
{
    public static class SupabaseService
    {
        public static Supabase.Client Client { get; private set; }

        public static async Task InitializeAsync()
        {
            Client = new Supabase.Client(
                "https://htusuxsjxxsudzxwjnvt.supabase.co",
                "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6Imh0dXN1eHNqeHhzdWR6eHdqbnZ0Iiwicm9sZSI6ImFub24iLCJpYXQiOjE3NjYxNjc5MjcsImV4cCI6MjA4MTc0MzkyN30.pBVCYJIGIYq71vQmBjxCrAYEOS8oqrphd16xCtTdABA",
                new SupabaseOptions
                {
                    AutoConnectRealtime = false,
                    AutoRefreshToken = true
                }
            );

            await Client.InitializeAsync();
        }
    }
}
