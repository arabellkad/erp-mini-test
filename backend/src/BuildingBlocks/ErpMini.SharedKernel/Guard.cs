namespace ErpMini.SharedKernel;

public static class Guard
{
    public static void Against(bool condition, Error error, IReadOnlyDictionary<string, object?>? details = null)
    {
        if (condition)
        {
            throw new DomainException(error, details);
        }
    }
}
