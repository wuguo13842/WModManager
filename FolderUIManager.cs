using System;
using System.Collections.Generic;
using System.Linq;
using Duckov.Modding;
using Duckov.Modding.UI;
using Duckov.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WModManager
{
    public class FolderUIManager
    {
        private ModBehaviour modBehaviour;
        private FolderSystem folderSystem;
        private DragDropManager dragDropManager;
        
        // UI引用
        private ModManagerUI modManagerUI;
        private Transform modListContainer;
        private PrefabPool<ModEntry> originalModPool;
        
        // 文件夹UI池
        private PrefabPool<FolderEntry> folderPool;
        private GameObject folderEntryTemplate;
        
        // 状态管理
        private string currentFolderId;
        private List<string> selectedMods = new List<string>();
        private bool isInitialized = false;

        // UI元素
        private Button createFolderButton;
        private Button backButton;
        private Text pathText;

        // 特殊文件夹条目（用于替换顶部Mod位置）
        private FolderEntry topFolderEntry;

        public void Initialize(ModBehaviour behaviour, FolderSystem system, DragDropManager dragManager)
        {
            modBehaviour = behaviour;
            folderSystem = system;
            dragDropManager = dragManager;
            
            modBehaviour.Log("初始化文件夹UI管理器");
        }

        public void Enable()
        {
            if (!isInitialized)
            {
                InitializeUI();
                isInitialized = true;
            }
            
            RefreshUI();
            modBehaviour.Log("文件夹UI管理器已启用");
        }

        public void Disable()
        {
            // 清理UI元素
            if (createFolderButton != null)
                UnityEngine.Object.Destroy(createFolderButton.gameObject);
            
            if (backButton != null) 
                UnityEngine.Object.Destroy(backButton.gameObject);
            
            if (pathText != null)
                UnityEngine.Object.Destroy(pathText.gameObject);

            if (topFolderEntry != null)
                UnityEngine.Object.Destroy(topFolderEntry.gameObject);

            folderPool?.ReleaseAll();
            modBehaviour.Log("文件夹UI管理器已禁用");
        }

        public void Cleanup()
        {
            Disable();
            folderPool = null;
            isInitialized = false;
        }

        #region UI初始化
        void InitializeUI()
        {
            FindModManagerUI();
            CreateFolderEntryTemplate();
            CreateUIPool();
            CreateControlButtons();
            CreateTopFolderEntry();
            
            currentFolderId = folderSystem.GetRootFolderId();
            modBehaviour.Log("文件夹UI初始化完成");
        }

        void FindModManagerUI()
        {
            modManagerUI = UnityEngine.Object.FindObjectOfType<ModManagerUI>();
            if (modManagerUI == null)
            {
                modBehaviour.LogError("找不到ModManagerUI");
                return;
            }

            // 通过反射获取私有_pool字段
            var poolField = typeof(ModManagerUI).GetField("_pool", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (poolField != null)
            {
                originalModPool = poolField.GetValue(modManagerUI) as PrefabPool<ModEntry>;
                if (originalModPool != null)
                {
                    modListContainer = originalModPool.poolParent;
                    modBehaviour.Log($"通过反射找到mod列表容器: {modListContainer.name}");
                    return;
                }
            }

            // 通过ScrollRect查找
            var scrollRect = modManagerUI.GetComponentInChildren<ScrollRect>();
            if (scrollRect != null)
            {
                modListContainer = scrollRect.content;
                modBehaviour.Log($"通过ScrollRect找到容器: {modListContainer.name}");
                return;
            }

            modBehaviour.LogError("无法找到合适的Mod列表容器");
        }

        void CreateFolderEntryTemplate()
        {
            if (originalModPool == null) 
            {
                modBehaviour.LogError("无法创建文件夹条目模板：originalModPool为null");
                return;
            }

            // 基于ModEntry创建文件夹条目模板
            var modEntryTemplate = originalModPool.Prefab;
            if (modEntryTemplate == null)
            {
                modBehaviour.LogError("无法创建文件夹条目模板：modEntryTemplate为null");
                return;
            }

            folderEntryTemplate = UnityEngine.Object.Instantiate(modEntryTemplate.gameObject);
            folderEntryTemplate.name = "FolderEntryTemplate";
            
            // 只需要添加FolderEntry组件，UI元素会在每个实例中动态创建
            var folderEntry = folderEntryTemplate.AddComponent<FolderEntry>();
            UnityEngine.Object.DestroyImmediate(folderEntryTemplate.GetComponent<ModEntry>());
            
            // 隐藏模板
            folderEntryTemplate.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(folderEntryTemplate);
            
            modBehaviour.Log("文件夹条目模板创建完成（简化版）");
        }

        void CreateUIPool()
        {
            if (folderEntryTemplate == null) return;

            var folderEntryComponent = folderEntryTemplate.GetComponent<FolderEntry>();
            folderPool = new PrefabPool<FolderEntry>(folderEntryComponent, modListContainer);
            modBehaviour.Log("文件夹UI对象池创建完成");
        }

        void CreateTopFolderEntry()
        {
            if (folderEntryTemplate == null || modListContainer == null) return;

            // 创建特殊的顶部文件夹条目
            var topFolderGO = UnityEngine.Object.Instantiate(folderEntryTemplate);
            topFolderGO.name = "TopFolderEntry";
            
            topFolderEntry = topFolderGO.GetComponent<FolderEntry>();
            if (topFolderEntry != null)
            {
                // 设置为根文件夹
                var rootFolder = folderSystem.GetFolder(folderSystem.GetRootFolderId());
                if (rootFolder != null)
                {
                    topFolderEntry.Setup(this, modBehaviour, rootFolder, folderSystem);
                }
                
                // 设置为顶部文件夹样式
                topFolderEntry.SetAsTopFolder(OnTopFolderClicked);
                
                // 激活并设置父级
                topFolderGO.SetActive(true);
                topFolderEntry.transform.SetParent(modListContainer, false);
                topFolderEntry.transform.SetAsFirstSibling();
                
                modBehaviour.Log("顶部文件夹条目创建完成");
            }
        }

        void CreateControlButtons()
        {
            if (modManagerUI == null) return;

            // 查找合适的父级来放置控制按钮
            var contentTransform = modManagerUI.transform.Find("Content");
            if (contentTransform == null) 
            {
                contentTransform = modManagerUI.transform;
            }

            // 创建创建文件夹按钮
            var buttonTemplate = modManagerUI.GetComponentInChildren<Button>();
            if (buttonTemplate != null)
            {
                createFolderButton = UnityEngine.Object.Instantiate(buttonTemplate, contentTransform);
                createFolderButton.name = "CreateFolderButton";
                createFolderButton.onClick.RemoveAllListeners();
                createFolderButton.onClick.AddListener(OnCreateFolderClicked);
                
                // 设置按钮文本
                var text = createFolderButton.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                if (text != null) text.text = "新建文件夹";
                
                // 调整按钮位置到左上角
                var rectTransform = createFolderButton.GetComponent<RectTransform>();
                rectTransform.anchoredPosition = new Vector2(-200, 50);
            }

            // 创建返回按钮
            backButton = UnityEngine.Object.Instantiate(buttonTemplate, contentTransform);
            backButton.name = "BackButton";
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(OnBackButtonClicked);
            
            var backText = backButton.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            if (backText != null) backText.text = "返回上级";
            
            var backRect = backButton.GetComponent<RectTransform>();
            backRect.anchoredPosition = new Vector2(200, 50);

            // 创建路径显示文本
            CreatePathText(contentTransform);
        }

        void CreatePathText(Transform parent)
        {
            var textObject = new GameObject("FolderPathText");
            textObject.transform.SetParent(parent);
            
            var rectTransform = textObject.AddComponent<RectTransform>();
            rectTransform.anchoredPosition = new Vector2(0, 80);
            rectTransform.sizeDelta = new Vector2(400, 30);
            
            pathText = textObject.AddComponent<Text>();
            pathText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            pathText.fontSize = 14;
            pathText.alignment = TextAnchor.MiddleCenter;
            pathText.text = "当前位置: 根目录";
        }
        #endregion

        #region UI刷新 - 核心修改
        public void RefreshUI()
        {
            if (!isInitialized || modManagerUI == null) 
            {
                modBehaviour.Log("UI未初始化或ModManagerUI为null，跳过刷新");
                return;
            }

            // 更新所有文件夹条目
            UpdateAllFolderEntries();
            
            // 确保顶部文件夹条目在最前面
            EnsureTopFolderPosition();
            
            // 更新路径和控制按钮
            UpdatePathDisplay();
            UpdateControlButtons();
            
            modBehaviour.Log($"刷新UI - 当前文件夹: {currentFolderId}");
        }

        void UpdateAllFolderEntries()
        {
            if (folderPool?.ActiveEntries != null)
            {
                foreach (var folderEntry in folderPool.ActiveEntries)
                {
                    if (folderEntry != null)
                    {
                        folderEntry.RefreshUI();
                    }
                }
            }
            
            // 更新顶部文件夹
            if (topFolderEntry != null)
            {
                topFolderEntry.RefreshUI();
            }
        }

        void EnsureTopFolderPosition()
        {
            if (topFolderEntry != null && modListContainer != null)
            {
                // 强制将顶部文件夹条目设置为第一个子对象
                topFolderEntry.transform.SetAsFirstSibling();
            }
        }
        #endregion

        #region 文件夹操作
        public void EnterFolder(string folderId)
        {
            currentFolderId = folderId;
            
            // 显示该文件夹中的Mod，隐藏其他Mod
            FilterModsByFolder(folderId);
            
            RefreshUI();
            modBehaviour.Log($"进入文件夹: {folderId}");
        }

        void FilterModsByFolder(string folderId)
        {
            if (originalModPool?.ActiveEntries == null) 
            {
                modBehaviour.Log("没有活动的Mod条目可以过滤");
                return;
            }

            var modsInFolder = folderSystem.GetModsInFolder(folderId);
            int visibleModCount = 0;
            
            // 获取所有Mod条目的ModInfo并过滤显示
            foreach (var modEntry in originalModPool.ActiveEntries)
            {
                if (modEntry == null) continue;
                
                // 使用反射获取ModInfo
                var modInfoField = typeof(ModEntry).GetField("info", 
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                
                if (modInfoField != null)
                {
                    try
                    {
                        var modInfo = modInfoField.GetValue(modEntry) as ModInfo?;
                        if (modInfo.HasValue)
                        {
                            bool shouldShow = modsInFolder.Contains(modInfo.Value.name);
                            modEntry.gameObject.SetActive(shouldShow);
                            
                            if (shouldShow) visibleModCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        modBehaviour.LogError($"过滤Mod时出错: {ex.Message}");
                    }
                }
            }
            
            modBehaviour.Log($"过滤后显示 {visibleModCount} 个Mod在文件夹 {folderId} 中");
        }

        public void NavigateToParent()
        {
            var currentFolder = folderSystem.GetFolder(currentFolderId);
            if (currentFolder != null && !string.IsNullOrEmpty(currentFolder.parentFolderId))
            {
                EnterFolder(currentFolder.parentFolderId);
            }
            else
            {
                // 如果已经是根目录，显示所有Mod
                ShowAllMods();
                currentFolderId = folderSystem.GetRootFolderId();
                RefreshUI();
            }
        }

        void ShowAllMods()
        {
            if (originalModPool?.ActiveEntries == null) return;
            
            foreach (var modEntry in originalModPool.ActiveEntries)
            {
                if (modEntry != null)
                    modEntry.gameObject.SetActive(true);
            }
            
            modBehaviour.Log("显示所有Mod");
        }

        void UpdatePathDisplay()
        {
            if (pathText != null)
            {
                var path = folderSystem.GetFolderPath(currentFolderId);
                pathText.text = string.IsNullOrEmpty(path) ? "当前位置: 根目录" : $"当前位置: {path}";
            }
        }

        void UpdateControlButtons()
        {
            // 如果在根目录，隐藏返回按钮
            if (backButton != null)
            {
                backButton.gameObject.SetActive(currentFolderId != folderSystem.GetRootFolderId());
            }
        }
        #endregion

        #region 事件处理
        public void OnFolderStructureChanged(string folderId)
        {
            RefreshUI();
        }

        public void HandleDragOperation(List<string> modNames, Vector2 position)
        {
            modBehaviour.Log($"拖放操作: {modNames.Count} 个mod");
        }

        public void HandleDropOperation(List<string> modNames, string targetFolderId)
        {
            foreach (var modName in modNames)
            {
                folderSystem.AddModToFolder(modName, targetFolderId);
            }
            RefreshUI();
            modBehaviour.Log($"将 {modNames.Count} 个mod放入文件夹");
        }

        void OnCreateFolderClicked()
        {
            var folderCount = folderSystem.GetChildFolders(currentFolderId).Count;
            var folderName = $"新建文件夹{(folderCount > 0 ? " " + (folderCount + 1) : "")}";
            
            folderSystem.CreateFolder(folderName, currentFolderId);
            RefreshUI();
            modBehaviour.Log($"创建新文件夹: {folderName}");
        }

        void OnBackButtonClicked()
        {
            NavigateToParent();
            modBehaviour.Log("返回上级目录");
        }

        // 顶部文件夹条目的点击处理
        public void OnTopFolderClicked()
        {
            // 如果当前在子文件夹，返回根目录
            if (currentFolderId != folderSystem.GetRootFolderId())
            {
                NavigateToParent();
            }
            // 否则可以展开/收起文件夹列表（如果需要的话）
        }
        #endregion

        #region 公共方法
        public string GetCurrentFolderId()
        {
            return currentFolderId;
        }

        public bool IsInRootFolder()
        {
            return currentFolderId == folderSystem.GetRootFolderId();
        }

        public FolderEntry GetTopFolderEntry()
        {
            return topFolderEntry;
        }
        #endregion

        #region 高亮管理
        public void HighlightFolderForDrop(string folderId, bool highlight)
        {
            // 如果这是顶部文件夹条目
            if (folderId == folderSystem.GetRootFolderId() && topFolderEntry != null)
            {
                topFolderEntry.SetDropHighlight(highlight);
                return;
            }
            
            // 查找并高亮对应的文件夹条目
            foreach (var folderEntry in GetActiveFolderEntries())
            {
                if (folderEntry.GetFolderId() == folderId)
                {
                    folderEntry.SetDropHighlight(highlight);
                    break;
                }
            }
        }

        public void ClearAllDropHighlights()
        {
            // 清除顶部文件夹条目的高亮
            if (topFolderEntry != null)
            {
                topFolderEntry.SetDropHighlight(false);
            }
            
            // 清除所有文件夹条目的高亮
            foreach (var folderEntry in GetActiveFolderEntries())
            {
                folderEntry.SetDropHighlight(false);
            }
        }

        List<FolderEntry> GetActiveFolderEntries()
        {
            var entries = new List<FolderEntry>();
            if (folderPool?.ActiveEntries != null)
            {
                entries.AddRange(folderPool.ActiveEntries);
            }
            return entries;
        }
        #endregion

        #region 文件夹操作回调
        public void OnDeleteFolder(string folderId)
        {
            folderSystem.DeleteFolder(folderId);
            RefreshUI();
            modBehaviour.Log($"删除文件夹: {folderId}");
        }

        public void OnRenameFolder(string folderId)
        {
            // 这里可以弹出重命名对话框
            // 暂时先简单重命名
            var folder = folderSystem.GetFolder(folderId);
            if (folder != null)
            {
                var newName = folder.folderName + " (重命名)";
                folderSystem.RenameFolder(folderId, newName);
                RefreshUI();
            }
            modBehaviour.Log($"重命名文件夹: {folderId}");
        }
        #endregion
    }
}