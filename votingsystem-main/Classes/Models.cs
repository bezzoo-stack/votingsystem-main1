using System;
using System.Collections.Generic;

namespace STIVotingSystem.Classes
{
    public class Student
    {
        public string StudentID { get; set; }
        public string FullName { get; set; }
        public string PasswordHash { get; set; }
        public string Program { get; set; }
        public string YearLevel { get; set; }
        public string Email { get; set; }
        public bool IsActive { get; set; }
    }

    public class AdminUser
    {
        public int AdminID { get; set; }
        public string Username { get; set; }
        public string PasswordHash { get; set; }
        public string FullName { get; set; }
        public bool IsActive { get; set; }
    }

    public class Election
    {
        public int ElectionID { get; set; }
        public string ElectionTitle { get; set; }
        public DateTime StartDateTime { get; set; }
        public DateTime EndDateTime { get; set; }
        public string Status { get; set; }
        public string ResultReleaseRule { get; set; }
        public bool IsActive { get; set; }
    }

    public class Position
    {
        public int PositionID { get; set; }
        public string PositionName { get; set; }
        public int MaxVotes { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }

        public bool AllowsMultiple
        {
            get { return MaxVotes > 1; }
        }
    }

    public class Candidate
    {
        public int CandidateID { get; set; }
        public int ElectionID { get; set; }
        public int PositionID { get; set; }
        public string PositionName { get; set; }
        public string CandidateName { get; set; }
        public string StudentID { get; set; }
        public string Program { get; set; }
        public string YearLevel { get; set; }
        public string PartyName { get; set; }
        public string Platform { get; set; }
        public string PhotoPath { get; set; }
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
    }

    
    public class VoteSelection
    {
        public int PositionID { get; set; }
        public string PositionName { get; set; }
        public List<int> CandidateIDs { get; set; }

        public VoteSelection()
        {
            CandidateIDs = new List<int>();
        }
    }

   
    public class ReviewItem
    {
        public int PositionID { get; set; }
        public int CandidateID { get; set; }
        public string PositionName { get; set; }
        public string CandidateName { get; set; }
        public string PartyName { get; set; }
        public int MaxVotes { get; set; }
    }
}