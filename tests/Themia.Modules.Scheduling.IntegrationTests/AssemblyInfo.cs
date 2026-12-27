using Xunit;

// Quartz's LogContext is a process-global static, and the test suite shares one Testcontainer. Run the
// assembly serially so scheduler classes don't overwrite each other's log provider or contend on the
// shared container.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
