using System.Collections.Generic;
using LastGamble.Core;
using UnityEngine;

namespace LastGamble.Data
{
    public enum CharacterId
    {
        Protagonist = 0,
        Player2 = 1,
        Player3 = 2,
        Player4 = 3,
        Reaper = 4,
    }

    public enum ProfileUnlock
    {
        /// <summary>그 상대를 이기면 열린다.</summary>
        DefeatInMatch,

        /// <summary>엔딩을 보면 열린다 (주인공).</summary>
        AfterEnding,
    }

    /// <summary>
    /// 캐릭터 소개 (CLAUDE.md 3장): 이름, 나이, 직업, 사연, 해금 조건.
    /// 문구는 에셋(Assets/Data/Characters)에서 고친다. 게임 중에는 상대의 사연을 알 수 없다.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Gamble/Character Profile", fileName = "Profile_")]
    public sealed class CharacterProfile : ScriptableObject
    {
        [SerializeField] private CharacterId id;
        [SerializeField] private string displayName;
        [SerializeField] private int age;
        [SerializeField] private string job;
        [SerializeField, TextArea(4, 12)] private string story;
        [SerializeField] private ProfileUnlock unlock;

        public CharacterId Id => id;

        public string DisplayName => displayName;

        public string Story => story;

        public ProfileUnlock Unlock => unlock;

        /// <summary>예: "플레이어 2 (47세, 가정주부)"</summary>
        public string Title => age > 0 ? displayName + " (" + age + "세, " + job + ")" : displayName;

        public static CharacterId FromOpponent(OpponentId opponent)
        {
            switch (opponent)
            {
                case OpponentId.Player2:
                    return CharacterId.Player2;
                case OpponentId.Player3:
                    return CharacterId.Player3;
                case OpponentId.Player4:
                    return CharacterId.Player4;
                default:
                    return CharacterId.Reaper;
            }
        }

        /// <summary>이긴 상대 목록과 엔딩 여부로 열렸는지 판단한다.</summary>
        public bool IsUnlocked(IReadOnlyList<OpponentId> defeated, bool endingSeen)
        {
            if (endingSeen)
            {
                return true;
            }

            if (unlock == ProfileUnlock.AfterEnding)
            {
                return false;
            }

            foreach (OpponentId opponent in defeated)
            {
                if (FromOpponent(opponent) == id)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>씬 빌더가 기획서 초안으로 채울 때 사용.</summary>
        public void Initialize(CharacterId newId, string newName, int newAge, string newJob, string newStory, ProfileUnlock newUnlock)
        {
            id = newId;
            displayName = newName;
            age = newAge;
            job = newJob;
            story = newStory;
            unlock = newUnlock;
        }
    }
}
