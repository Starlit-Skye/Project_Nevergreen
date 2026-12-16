using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Nevergreen.Data
{
    [Serializable]
    public class PartyMemberDTO
    {
        public string characterId;
        public int currentHP; // -1 represents null (max HP)
        public int level;
        public List<string> equippedSkillIds = new List<string>();
        public List<string> unlockedSkillIds = new List<string>();
        public List<string> perfectionIds = new List<string>();
        public List<string> imperfectionIds = new List<string>();
        public List<string> equippedTrinketIds = new List<string>();
    }

    [Serializable]
    public class BossProbabilityDTO
    {
        public string formationId;
        public float chance;
    }

    [Serializable]
    public class SaveDataDTO
    {
        public bool hasActiveRun;
        public int roomProgression;
        public int parts;
        public int scraps;
        public int exhaustionRound;
        public string nextRoomId;
        public string lastSelectedFormationId;
        public List<PartyMemberDTO> party = new List<PartyMemberDTO>();
        public bool roomCompleted;
        public List<string> nextRoomChoices = new List<string>();
    }

    [Serializable]
    public class ProfileSaveDataDTO
    {
        public List<BossProbabilityDTO> bossChances = new List<BossProbabilityDTO>();
        public List<string> seenTutorialIds = new List<string>();
        public int runCount;
    }

    /// <summary>
    /// Handles serialization and AES-256 encryption of the current RunSessionManager state.
    /// </summary>
    public static class SaveManager
    {
        private static string _customRunSavePath;
        private static string _customProfileSavePath;

        private static string RunSavePath => _customRunSavePath ?? Path.Combine(Application.persistentDataPath, "run.dat");
        private static string ProfileSavePath => _customProfileSavePath ?? Path.Combine(Application.persistentDataPath, "profile.dat");

        /// <summary>
        /// Sets temporary save paths override for unit tests.
        /// Pass null to restore the default production paths.
        /// </summary>
        public static void SetSavePathsForTesting(string runPath, string profilePath)
        {
            _customRunSavePath = runPath;
            _customProfileSavePath = profilePath;
        }

        // Fixed obfuscated key for simple local AES encryption
        private static readonly byte[] Key = new byte[] {
            0x4F, 0x21, 0x7A, 0x98, 0xC3, 0x11, 0x4D, 0xBA,
            0x66, 0x20, 0xEE, 0x99, 0x01, 0x4B, 0x55, 0x1A,
            0x32, 0x67, 0x89, 0xAA, 0xBB, 0xCC, 0xDD, 0xEE,
            0xFF, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77
        };
        private static readonly byte[] IV = new byte[] {
            0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77,
            0x88, 0x99, 0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF
        };

        /// <summary>
        /// Maps the active run state to a JSON string, encrypts it, and writes to disk.
        /// </summary>
        public static void SaveRun()
        {
            var dto = new SaveDataDTO
            {
                hasActiveRun = true,
                roomProgression = RunSessionManager.RoomProgression,
                parts = RunSessionManager.Parts,
                scraps = RunSessionManager.Scraps,
                exhaustionRound = RunSessionManager.PreCombatExhaustionRound,
                nextRoomId = RunSessionManager.NextRoomData != null 
                    ? RunSessionManager.NextRoomData.roomId 
                    : (RunSessionManager.CurrentRoomData != null ? RunSessionManager.CurrentRoomData.roomId : null),
                lastSelectedFormationId = RunSessionManager.LastSelectedFormation != null ? RunSessionManager.LastSelectedFormation.formationId : null,
                party = new List<PartyMemberDTO>(),
                roomCompleted = RunSessionManager.RoomCompleted,
                nextRoomChoices = RunSessionManager.NextRoomChoices != null 
                    ? RunSessionManager.NextRoomChoices.Where(r => r != null).Select(r => r.roomId).ToList() 
                    : new List<string>()
            };

            foreach (var member in RunSessionManager.CurrentParty)
            {
                if (member == null) continue;
                
                var pDto = new PartyMemberDTO
                {
                    characterId = member.character != null ? member.character.characterId : null,
                    currentHP = member.preCombatHP ?? -1,
                    level = member.currentLevel,
                    equippedSkillIds = member.equippedSkills.Where(s => s != null).Select(s => s.skillId).ToList(),
                    unlockedSkillIds = member.unlockedSkills.Where(s => s != null).Select(s => s.skillId).ToList(),
                    perfectionIds = member.perfections.Where(t => t != null).Select(t => t.traitId).ToList(),
                    imperfectionIds = member.imperfections.Where(t => t != null).Select(t => t.traitId).ToList(),
                    equippedTrinketIds = member.equippedTrinkets.Where(t => t != null).Select(t => t.trinketId).ToList()
                };
                dto.party.Add(pDto);
            }

            string json = JsonUtility.ToJson(dto, false);
            byte[] encryptedData = EncryptAES(json);
            File.WriteAllBytes(RunSavePath, encryptedData);
            
            Debug.Log($"[SaveManager] Run saved successfully to {RunSavePath}");
        }

        /// <summary>
        /// Reads the encrypted save file, decrypts it, and populates RunSessionManager.
        /// </summary>
        public static bool LoadRun()
        {
            if (!File.Exists(RunSavePath)) return false;

            try
            {
                byte[] encryptedData = File.ReadAllBytes(RunSavePath);
                string json = DecryptAES(encryptedData);
                SaveDataDTO dto = JsonUtility.FromJson<SaveDataDTO>(json);

                if (!dto.hasActiveRun)
                {
                    return false;
                }

                var db = GameDatabase.Instance;
                if (db == null)
                {
                    Debug.LogError("[SaveManager] Cannot load run: GameDatabase instance is null.");
                    return false;
                }

                RunSessionManager.Clear();
                RunSessionManager.RoomProgression = dto.roomProgression;
                RunSessionManager.Parts = dto.parts;
                RunSessionManager.Scraps = dto.scraps;
                RunSessionManager.ExhaustionRound = dto.exhaustionRound;
                RunSessionManager.PreCombatExhaustionRound = dto.exhaustionRound;
                RunSessionManager.RoomCompleted = dto.roomCompleted;

                // Lookup NextRoomChoices
                RunSessionManager.NextRoomChoices.Clear();
                if (dto.nextRoomChoices != null && db.RoomDatabase != null)
                {
                    foreach (var roomId in dto.nextRoomChoices)
                    {
                        var room = FindRoomById(db.RoomDatabase, roomId);
                        if (room != null)
                        {
                            RunSessionManager.NextRoomChoices.Add(room);
                        }
                    }
                }

                // Lookup NextRoomData
                if (!string.IsNullOrEmpty(dto.nextRoomId) && db.RoomDatabase != null)
                {
                    RunSessionManager.NextRoomData = FindRoomById(db.RoomDatabase, dto.nextRoomId);
                }

                // Lookup LastSelectedFormation
                if (!string.IsNullOrEmpty(dto.lastSelectedFormationId) && db.EnemyFormationDatabase != null)
                {
                    var allFormations = new List<EnemyFormationData>();
                    allFormations.AddRange(db.EnemyFormationDatabase.trivialFormations);
                    allFormations.AddRange(db.EnemyFormationDatabase.earlyGameFormations);
                    allFormations.AddRange(db.EnemyFormationDatabase.midGameFormations);
                    allFormations.AddRange(db.EnemyFormationDatabase.lateGameFormations);
                    allFormations.AddRange(db.EnemyFormationDatabase.eliteFormations);
                    allFormations.AddRange(db.EnemyFormationDatabase.bossFormations);
                    
                    var formation = allFormations.FirstOrDefault(f => f != null && f.formationId == dto.lastSelectedFormationId);
                    if (formation != null)
                    {
                        RunSessionManager.LastSelectedFormation = formation;
                        RunSessionManager.ShouldUseSavedFormation = !dto.roomCompleted;
                    }
                }

                // Lookup Party
                foreach (var pDto in dto.party)
                {
                    var member = new PartyMemberInfo();
                    
                    // Lookup Character
                    if (!string.IsNullOrEmpty(pDto.characterId))
                    {
                        if (db.GlobalConfig != null && db.GlobalConfig.ceciliaData != null && db.GlobalConfig.ceciliaData.characterId == pDto.characterId)
                        {
                            member.character = db.GlobalConfig.ceciliaData;
                        }
                        else if (db.MarionetteDatabase != null)
                        {
                            member.character = db.MarionetteDatabase.marionettes.FirstOrDefault(m => m != null && m.characterId == pDto.characterId);
                        }
                    }

                    member.currentLevel = pDto.level > 0 ? pDto.level : 1;
                    member.preCombatHP = pDto.currentHP == -1 ? (int?)null : pDto.currentHP;
                    member.currentHP = member.preCombatHP;

                    // Lookup Traits
                    if (db.TraitDatabase != null)
                    {
                        foreach (string tId in pDto.perfectionIds)
                        {
                            var trait = db.TraitDatabase.perfections.FirstOrDefault(t => t != null && t.traitId == tId);
                            if (trait != null) member.perfections.Add(trait);
                        }
                        foreach (string tId in pDto.imperfectionIds)
                        {
                            var trait = db.TraitDatabase.imperfections.FirstOrDefault(t => t != null && t.traitId == tId);
                            if (trait != null) member.imperfections.Add(trait);
                        }
                    }

                    // Lookup Skills
                    // We search through Cecilia's and the Marionette's total pools to find the exact skill.
                    var availableSkillPool = new List<SkillData>();
                    if (member.character != null)
                    {
                        if (member.character.totalSkillPool != null) availableSkillPool.AddRange(member.character.totalSkillPool);
                        if (member.character.availableSkills != null) availableSkillPool.AddRange(member.character.availableSkills);
                    }

                    foreach (string sId in pDto.equippedSkillIds)
                    {
                        var skill = availableSkillPool.FirstOrDefault(s => s != null && s.skillId == sId);
                        if (skill != null) member.equippedSkills.Add(skill);
                    }

                    foreach (string sId in pDto.unlockedSkillIds)
                    {
                        var skill = availableSkillPool.FirstOrDefault(s => s != null && s.skillId == sId);
                        if (skill != null) member.unlockedSkills.Add(skill);
                    }

                    // Lookup Trinkets
                    if (db.TrinketDatabase != null)
                    {
                        foreach (string trId in pDto.equippedTrinketIds)
                        {
                            var trinket = db.TrinketDatabase.trinkets.FirstOrDefault(t => t != null && t.trinketId == trId);
                            if (trinket != null) member.equippedTrinkets.Add(trinket);
                        }
                    }

                    RunSessionManager.CurrentParty.Add(member);
                }

                Debug.Log("[SaveManager] Run loaded successfully.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to load run: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Sets hasActiveRun to false and clears run state, persisting the file for analytics or meta-progression.
        /// </summary>
        public static void ClearActiveRun()
        {
            var dto = new SaveDataDTO { hasActiveRun = false };
            
            string json = JsonUtility.ToJson(dto, false);
            byte[] encryptedData = EncryptAES(json);
            File.WriteAllBytes(RunSavePath, encryptedData);
            
            Debug.Log("[SaveManager] Active run cleared.");
        }

        /// <summary>
        /// Checks if there is an ongoing run without loading the full state.
        /// </summary>
        public static bool HasSavedRun()
        {
            if (!File.Exists(RunSavePath)) return false;

            try
            {
                byte[] encryptedData = File.ReadAllBytes(RunSavePath);
                string json = DecryptAES(encryptedData);
                SaveDataDTO dto = JsonUtility.FromJson<SaveDataDTO>(json);
                return dto.hasActiveRun;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns the total number of runs started in the persisted profile (0 if none).
        /// </summary>
        public static int GetRunCount()
        {
            var profile = LoadProfile();
            return profile != null ? profile.runCount : 0;
        }

        /// <summary>
        /// Increments the persisted meta-progression run count by 1 and saves the profile.
        /// </summary>
        public static void IncrementRunCount()
        {
            SaveProfileInternal(GetRunCount() + 1);
        }

        /// <summary>
        /// Serializes and saves the meta-progression profile to disk.
        /// </summary>
        public static void SaveProfile()
        {
            SaveProfileInternal(null);
        }

        private static void SaveProfileInternal(int? runCountOverride)
        {
            var existingProfile = LoadProfile();
            var dto = new ProfileSaveDataDTO
            {
                runCount = runCountOverride ?? (existingProfile != null ? existingProfile.runCount : 0)
            };

            foreach (var kvp in RunSessionManager.BossFormationChances)
            {
                dto.bossChances.Add(new BossProbabilityDTO
                {
                    formationId = kvp.Key,
                    chance = kvp.Value
                });
            }

            var tutorialManager = Nevergreen.UI.TutorialPopupManager.Instance;
            if (tutorialManager != null)
            {
                foreach (var tutorialId in tutorialManager.SeenTutorialIds)
                {
                    if (!string.IsNullOrEmpty(tutorialId))
                    {
                        dto.seenTutorialIds.Add(tutorialId);
                    }
                }
            }
            else if (existingProfile != null && existingProfile.seenTutorialIds != null)
            {
                foreach (var tutorialId in existingProfile.seenTutorialIds)
                {
                    if (!string.IsNullOrEmpty(tutorialId))
                    {
                        dto.seenTutorialIds.Add(tutorialId);
                    }
                }
            }

            string json = JsonUtility.ToJson(dto, false);
            byte[] encryptedData = EncryptAES(json);
            File.WriteAllBytes(ProfileSavePath, encryptedData);

            Debug.Log($"[SaveManager] Profile saved successfully to {ProfileSavePath}");
        }

        /// <summary>
        /// Loads and decrypts the meta-progression profile from disk.
        /// Returns null if the file does not exist or fails to load.
        /// </summary>
        public static ProfileSaveDataDTO LoadProfile()
        {
            if (!File.Exists(ProfileSavePath)) return null;

            try
            {
                byte[] encryptedData = File.ReadAllBytes(ProfileSavePath);
                string json = DecryptAES(encryptedData);
                return JsonUtility.FromJson<ProfileSaveDataDTO>(json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to load profile: {ex.Message}");
                return null;
            }
        }

        private static byte[] EncryptAES(string plainText)
        {
            using (Aes aes = Aes.Create())
            {
                aes.Key = Key;
                aes.IV = IV;
                ICryptoTransform encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                    {
                        using (var sw = new StreamWriter(cs))
                        {
                            sw.Write(plainText);
                        }
                    }
                    return ms.ToArray();
                }
            }
        }

        private static string DecryptAES(byte[] cipherText)
        {
            using (Aes aesAlg = Aes.Create())
            {
                aesAlg.Key = Key;
                aesAlg.IV = IV;
                ICryptoTransform decryptor = aesAlg.CreateDecryptor(aesAlg.Key, aesAlg.IV);
                using (MemoryStream msDecrypt = new MemoryStream(cipherText))
                {
                    using (CryptoStream csDecrypt = new CryptoStream(msDecrypt, decryptor, CryptoStreamMode.Read))
                    {
                        using (StreamReader srDecrypt = new StreamReader(csDecrypt))
                        {
                            return srDecrypt.ReadToEnd();
                        }
                    }
                }
            }
        }

        private static RoomData FindRoomById(RoomDatabase roomDb, string roomId)
        {
            if (roomDb == null || string.IsNullOrEmpty(roomId)) return null;
            
            // Check availableRooms first
            var room = roomDb.availableRooms
                .Find(e => e != null && e.room != null && e.room.roomId == roomId)?.room;
            if (room != null) return room;
            
            // Check special rooms
            if (roomDb.healRoom != null && roomDb.healRoom.roomId == roomId) return roomDb.healRoom;
            if (roomDb.bossRoom != null && roomDb.bossRoom.roomId == roomId) return roomDb.bossRoom;
            
            return null;
        }
    }
}
