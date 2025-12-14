using System;
using System.Collections.Generic;
using System.Linq;
using Duckov.Modding;
using UnityEngine;
using static ES3;

namespace WModManager
{
    [Serializable]
    public class FolderData
    {
        public string folderId;
        public string folderName;
        public string parentFolderId;
        public List<string> modNames = new List<string>();
        public DateTime createdTime;
        public DateTime modifiedTime;

        public FolderData(string name, string parentId = null)
        {
            folderId = Guid.NewGuid().ToString();
            folderName = name;
            parentFolderId = parentId;
            createdTime = DateTime.Now;
            modifiedTime = DateTime.Now;
        }
    }

    [Serializable]
    public class FolderSystemData
    {
        public List<FolderData> folders = new List<FolderData>();
        public string rootFolderId = "root";
    }

    public class FolderSystem
    {
        private ModBehaviour modBehaviour;
        private FolderSystemData systemData;
        private const string SAVE_KEY = "WModManager_FolderSystem";

        // 事件定义
        public event Action OnFoldersChanged;
        public event Action<string> OnFolderStructureChanged; // folderId

        public void Initialize(ModBehaviour behaviour)
        {
            modBehaviour = behaviour;
            LoadData();
            modBehaviour.Log("文件夹系统初始化完成");
        }

        #region 数据持久化
        private void LoadData()
        {
            try
            {
                systemData = ES3.Load<FolderSystemData>(SAVE_KEY, new FolderSystemData());
                
                // 确保根文件夹存在
                if (systemData.folders.All(f => f.folderId != systemData.rootFolderId))
                {
                    var rootFolder = new FolderData("Root");
                    rootFolder.folderId = systemData.rootFolderId;
                    systemData.folders.Add(rootFolder);
                    SaveData();
                }

                modBehaviour.Log($"加载文件夹数据: {systemData.folders.Count} 个文件夹");
            }
            catch (Exception e)
            {
                modBehaviour.LogError($"加载文件夹数据失败: {e.Message}");
                systemData = new FolderSystemData();
                
                // 创建默认根文件夹
                var rootFolder = new FolderData("Root");
                rootFolder.folderId = systemData.rootFolderId;
                systemData.folders.Add(rootFolder);
                SaveData();
            }
        }

        public void SaveData()
        {
            try
            {
                ES3.Save(SAVE_KEY, systemData);
                modBehaviour.Log("文件夹数据保存成功");
            }
            catch (Exception e)
            {
                modBehaviour.LogError($"保存文件夹数据失败: {e.Message}");
            }
        }
        #endregion

        #region 文件夹管理
        public FolderData CreateFolder(string name, string parentFolderId = null)
        {
            if (string.IsNullOrEmpty(parentFolderId))
                parentFolderId = systemData.rootFolderId;

            var folder = new FolderData(name, parentFolderId);
            systemData.folders.Add(folder);
            
            folder.modifiedTime = DateTime.Now;
            SaveData();
            
            OnFoldersChanged?.Invoke();
            OnFolderStructureChanged?.Invoke(parentFolderId);
            
            modBehaviour.Log($"创建文件夹: {name} (ID: {folder.folderId})");
            return folder;
        }

        public bool DeleteFolder(string folderId)
        {
            var folder = GetFolder(folderId);
            if (folder == null) return false;

            // 检查是否是根文件夹
            if (folder.folderId == systemData.rootFolderId)
            {
                modBehaviour.LogError("不能删除根文件夹");
                return false;
            }

            // 移动所有子文件夹和mod到父文件夹
            var childFolders = GetChildFolders(folderId);
            foreach (var childFolder in childFolders)
            {
                childFolder.parentFolderId = folder.parentFolderId;
                childFolder.modifiedTime = DateTime.Now;
            }

            // 移动所有mod到父文件夹
            var parentFolder = GetFolder(folder.parentFolderId);
            if (parentFolder != null)
            {
                parentFolder.modNames.AddRange(folder.modNames);
                parentFolder.modifiedTime = DateTime.Now;
            }

            systemData.folders.Remove(folder);
            SaveData();
            
            OnFoldersChanged?.Invoke();
            OnFolderStructureChanged?.Invoke(folder.parentFolderId);
            
            modBehaviour.Log($"删除文件夹: {folder.folderName}");
            return true;
        }

        public bool RenameFolder(string folderId, string newName)
        {
            var folder = GetFolder(folderId);
            if (folder == null) return false;

            folder.folderName = newName;
            folder.modifiedTime = DateTime.Now;
            SaveData();
            
            OnFoldersChanged?.Invoke();
            modBehaviour.Log($"重命名文件夹: {folder.folderName}");
            return true;
        }
        #endregion

        #region Mod管理
        public bool AddModToFolder(string modName, string folderId)
        {
            var folder = GetFolder(folderId);
            if (folder == null) return false;

            // 从其他文件夹中移除这个mod
            RemoveModFromAllFolders(modName);

            if (!folder.modNames.Contains(modName))
            {
                folder.modNames.Add(modName);
                folder.modifiedTime = DateTime.Now;
                SaveData();
                
                OnFolderStructureChanged?.Invoke(folderId);
                modBehaviour.Log($"添加Mod到文件夹: {modName} -> {folder.folderName}");
                return true;
            }
            return false;
        }

        public bool RemoveModFromFolder(string modName, string folderId)
        {
            var folder = GetFolder(folderId);
            if (folder == null) return false;

            if (folder.modNames.Remove(modName))
            {
                folder.modifiedTime = DateTime.Now;
                SaveData();
                
                OnFolderStructureChanged?.Invoke(folderId);
                modBehaviour.Log($"从文件夹移除Mod: {modName} <- {folder.folderName}");
                return true;
            }
            return false;
        }

        public void RemoveModFromAllFolders(string modName)
        {
            foreach (var folder in systemData.folders)
            {
                if (folder.modNames.Remove(modName))
                {
                    folder.modifiedTime = DateTime.Now;
                }
            }
            SaveData();
            OnFoldersChanged?.Invoke();
        }

        public string GetModFolder(string modName)
        {
            foreach (var folder in systemData.folders)
            {
                if (folder.modNames.Contains(modName))
                    return folder.folderId;
            }
            return systemData.rootFolderId;
        }
        #endregion

        #region 查询方法
        public FolderData GetFolder(string folderId)
        {
            return systemData.folders.FirstOrDefault(f => f.folderId == folderId);
        }

        public List<FolderData> GetChildFolders(string parentFolderId)
        {
            return systemData.folders.Where(f => f.parentFolderId == parentFolderId).ToList();
        }

        public List<FolderData> GetFoldersInCurrentView(string currentFolderId)
        {
            return GetChildFolders(currentFolderId);
        }

        public List<string> GetModsInFolder(string folderId)
        {
            var folder = GetFolder(folderId);
            return folder?.modNames ?? new List<string>();
        }

        public bool IsModInFolder(string modName, string folderId)
        {
            var folder = GetFolder(folderId);
            return folder?.modNames.Contains(modName) ?? false;
        }

        public string GetRootFolderId()
        {
            return systemData.rootFolderId;
        }
        #endregion

        #region 工具方法
        public List<FolderData> GetAllFolders()
        {
            return systemData.folders.ToList();
        }

        public int GetFolderModCount(string folderId)
        {
            var folder = GetFolder(folderId);
            return folder?.modNames.Count ?? 0;
        }

        public string GetFolderPath(string folderId)
        {
            var path = new List<string>();
            var current = GetFolder(folderId);
            
            while (current != null && current.folderId != systemData.rootFolderId)
            {
                path.Insert(0, current.folderName);
                current = GetFolder(current.parentFolderId);
            }
            
            return string.Join(" / ", path);
        }
        #endregion
    }
}