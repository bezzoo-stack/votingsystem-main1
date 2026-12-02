using System;
using System.Collections.Generic;
using System.Configuration;
using System.Runtime.ExceptionServices;
using STIVotingSystem.Classes;

namespace ExceptionHandlingDemo
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (Array.IndexOf(args, "--wait-for-debugger") >= 0)
            {
                Console.WriteLine("Attach Visual Studio to ExceptionHandlingDemo.exe (PID "
                    + System.Diagnostics.Process.GetCurrentProcess().Id + ").");
                Console.WriteLine("Enable Break on Thrown for ArgumentException/ArgumentNullException, then press Enter here.");
                Console.ReadLine();
            }

            Console.WriteLine("IT1811 - Exception Handling Demo");
            Console.WriteLine("Actual method: VotingService.CastVote(string, int, Dictionary<int, List<int>>)");
            Console.WriteLine();

            if (ConfigurationManager.ConnectionStrings["VotingDB"] != null)
            {
                Console.Error.WriteLine("STOP: May VotingDB configuration. Hindi ligtas patakbuhin ang demo.");
                return Finish(args, 1);
            }

            Console.WriteLine("Safety: Walang VotingDB. CastVote receives invalid inputs only; partial ballots use validation only.");
            int passed = 0;

            if (RunCase("TEST 1: Null Student ID", null, new Dictionary<int, List<int>>(),
                typeof(ArgumentNullException), "studentId")) passed++;

            if (RunCase("TEST 2: Null ballot", "DEMO-ONLY", null,
                typeof(ArgumentNullException), "ballot")) passed++;

            if (RunCase("TEST 3: Empty Student ID", "", new Dictionary<int, List<int>>(),
                typeof(ArgumentException), "studentId")) passed++;

            if (RunCase("TEST 4: Whitespace Student ID", "   ", new Dictionary<int, List<int>>(),
                typeof(ArgumentException), "studentId")) passed++;

            if (RunCase("TEST 5: Empty ballot", "DEMO-ONLY", new Dictionary<int, List<int>>(),
                typeof(ArgumentException), "ballot", VoteResult.InvalidCount)) passed++;

            if (RunCase("TEST 6: All positions skipped", "DEMO-ONLY", new Dictionary<int, List<int>> {
                { 1, new List<int>() }, { 2, null }
            }, typeof(ArgumentException), "ballot", VoteResult.InvalidCount)) passed++;

            if (RunPartialCase("TEST 7: One selected position; other positions omitted", new Dictionary<int, List<int>> {
                { 1, new List<int> { 101 } }
            })) passed++;

            if (RunPartialCase("TEST 8: One selected position; null/empty skips", new Dictionary<int, List<int>> {
                { 1, new List<int> { 101 } }, { 2, null }, { 3, new List<int>() }
            })) passed++;

            if (RunPartialCase("TEST 9: Two selected positions; another skipped", new Dictionary<int, List<int>> {
                { 1, new List<int> { 101 } }, { 2, new List<int> { 201 } }, { 3, new List<int>() }
            })) passed++;

            if (RunPartialCase("TEST 10: Multiple candidates in one position", new Dictionary<int, List<int>> {
                { 1, new List<int> { 101, 102 } }, { 2, null }
            })) passed++;

            Console.WriteLine();
            Console.WriteLine("SUMMARY: " + passed + " PASS, " + (10 - passed) + " FAIL");
            if (passed == 10)
            {
                Console.WriteLine("Verified: exact exception types, parameter names, safe results, zero vote events.");
                Console.WriteLine("Partial ballots pass argument validation only; no candidate/eligibility/SQL tests or submissions.");
                Console.WriteLine("Walang database connection; walang student, election, o vote na binago.");
            }
            return Finish(args, passed == 10 ? 0 : 1);
        }

        private static bool RunCase(string heading, string studentId,
            Dictionary<int, List<int>> ballot, Type expectedType, string expectedParameter,
            VoteResult expectedResult = VoteResult.InvalidCandidate)
        {
            // sariling observations at event counter.
            var observed = new List<ArgumentException>();
            int voteEvents = 0;

            EventHandler<FirstChanceExceptionEventArgs> exceptionObserver = delegate(object sender, FirstChanceExceptionEventArgs e)
            {
                // ArgumentNullException inherits from ArgumentException.
                ArgumentException error = e.Exception as ArgumentException;
                if (error == null) return;
                observed.Add(error);
                Console.WriteLine("  THROWN (bago catch): " + error.GetType().Name);
                Console.WriteLine("  Parameter name    : " + error.ParamName);
            };
            VoteSubmittedEventHandler voteObserver = delegate(object sender, EventArgs e) { voteEvents++; };

            Console.WriteLine();
            Console.WriteLine(heading);
            AppDomain.CurrentDomain.FirstChanceException += exceptionObserver;
            VotingService.VoteSubmitted += voteObserver;
            try
            {
                // Actual existing method, not a copied implementation or a mock.
                VoteResult result = VotingService.CastVote(studentId, 1, ballot);
                Console.WriteLine("  Returned result   : " + result);
                Console.WriteLine("  Vote events       : " + voteEvents);

                bool passed = observed.Count == 1
                    && observed[0].GetType() == expectedType
                    && observed[0].ParamName == expectedParameter
                    && result == expectedResult
                    && voteEvents == 0;

                Console.WriteLine("  STATUS            : " + (passed ? "PASS" : "FAIL"));
                if (!passed)
                    Console.WriteLine("  Expected: one " + expectedType.Name + " for " + expectedParameter + ", " + expectedResult + ", zero events.");
                return passed;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("  STATUS            : FAIL");
                Console.Error.WriteLine("  Unexpected escaped exception: " + error.GetType().Name + " - " + error.Message);
                return false;
            }
            finally
            {
                // Observer lang ang demo; original CastVote() pa rin ang humahawak ng exceptions.
                AppDomain.CurrentDomain.FirstChanceException -= exceptionObserver;
                VotingService.VoteSubmitted -= voteObserver;
            }
        }

        private static bool RunPartialCase(string heading, Dictionary<int, List<int>> ballot)
        {
            Console.WriteLine();
            Console.WriteLine(heading);
            int voteEvents = 0;
            VoteSubmittedEventHandler voteObserver = delegate(object sender, EventArgs e) { voteEvents++; };
            VotingService.VoteSubmitted += voteObserver;
            try
            {
                // Never call CastVote with a nonempty ballot: only the pure production validator.
                VotingService.ValidateVoteArguments("DEMO-ONLY", ballot);
                bool passed = voteEvents == 0;
                Console.WriteLine("  Argument validation accepted; no ballot submitted. Events: " + voteEvents);
                Console.WriteLine("  STATUS            : " + (passed ? "PASS" : "FAIL"));
                return passed;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("  STATUS            : FAIL - " + error.GetType().Name);
                return false;
            }
            finally
            {
                VotingService.VoteSubmitted -= voteObserver;
            }
        }

        private static int Finish(string[] args, int exitCode)
        {
            if (Array.IndexOf(args, "--no-pause") < 0)
            {
                Console.WriteLine();
                Console.WriteLine("Press Enter para isara ang demo...");
                Console.ReadLine();
            }
            return exitCode;
        }
    }
}
