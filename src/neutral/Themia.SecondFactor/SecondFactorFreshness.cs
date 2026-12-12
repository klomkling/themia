using Microsoft.Extensions.Options;

namespace Themia.SecondFactor;

/// <summary>
/// A check-only answer to "is this proof a fresh strong second-factor verification?", using the same rule the service itself
/// applies before it removes a method, mints recovery codes or lets an admin reset another user.
/// </summary>
/// <remarks>
/// A host that gates its own sensitive action (not one of the service's operations) calls this instead of re-implementing the
/// rule, so the two cannot drift. It reads no store and writes nothing.
/// </remarks>
public interface ISecondFactorFreshness
{
    /// <summary>
    /// <see langword="true"/> when <paramref name="proof"/> is strong, did not come from a recovery code alone, and was made no
    /// longer ago than <see cref="SecondFactorOptions.StrongAuthMaxAge"/> (a proof stamped a couple of minutes in the future, from
    /// clock skew, still counts).
    /// </summary>
    /// <param name="proof">The proof the host holds for the caller, or <see langword="null"/> when there is none.</param>
    /// <remarks>
    /// <see langword="true"/> does not prove that the proof belongs to the current user, tenant or session: the host must read it
    /// from its own server-side session, never from client input. Nor is the proof consumed, so it authorizes any number of actions
    /// inside the window. It reads no store, so <see langword="true"/> also does not prove the method behind the proof is still
    /// enrolled. <see langword="false"/> also covers a user with only weak methods or none, so the host should offer a
    /// step-up or enrolment path rather than treat it as an error.
    /// </remarks>
    bool IsFreshStrong(MfaProof? proof);
}

internal sealed class SecondFactorFreshness(IOptions<SecondFactorOptions> options, TimeProvider time) : ISecondFactorFreshness
{
    public bool IsFreshStrong(MfaProof? proof) =>
        ProofFreshness.IsFreshStrong(proof, time.GetUtcNow(), options.Value.StrongAuthMaxAge);
}
