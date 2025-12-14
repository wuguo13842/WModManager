using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Duckov;
using Duckov.Modding;
using Duckov.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Duckov.Modding.UI;

namespace WModManager
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        // 日志系统变量
        private StreamWriter logWriter;
        private string logFilePath;
        private bool enableLogging = false;
        private const string MOD_NAME = "WModManager";
        private const string DEBUG_FILE_NAME = "WWSSADADBA";

        // 模块实例
        private FolderSystem folderSystem;
        private FolderUIManager folderUIManager;
        private DragDropManager dragDropManager;
        private InputHandler inputHandler;

        void Awake()
        {
            InitializeModules();
        }

        void OnDestroy()
        {
            CleanupModules();
        }

        void OnEnable()
        {
            EnableModules();
        }

        void OnDisable()
        {
            DisableModules();
        }

        void Update()
        {
            // 协调各模块更新
            inputHandler?.Update();
            dragDropManager?.Update();
        }

        #region 模块协调
        private void InitializeModules()
        {
            CheckDebugFile();
            InitializeLogging();
            
            Log("初始化文件夹分类系统模块...");

            // 按依赖顺序初始化模块
            folderSystem = new FolderSystem();
            folderSystem.Initialize(this);

            inputHandler = new InputHandler();
            inputHandler.Initialize(this);

            dragDropManager = new DragDropManager();
            dragDropManager.Initialize(this, folderSystem, inputHandler);

            folderUIManager = new FolderUIManager();
            folderUIManager.Initialize(this, folderSystem, dragDropManager);

            // 建立模块间通信
            SetupModuleConnections();

            Log("所有模块初始化完成");
        }

        private void SetupModuleConnections()
        {
            // 文件夹系统事件
            folderSystem.OnFoldersChanged += folderUIManager.RefreshUI;
            folderSystem.OnFolderStructureChanged += folderUIManager.OnFolderStructureChanged;

            // 拖放事件
            dragDropManager.OnDragOperation += folderUIManager.HandleDragOperation;
            dragDropManager.OnDropOperation += folderUIManager.HandleDropOperation;

            // 输入事件
            inputHandler.OnMultiSelectModifierChanged += dragDropManager.OnMultiSelectModifierChanged;

            // 关键修复：监听原生Mod事件，在原生UI刷新后执行我们的刷新
            ModManager.OnScan += OnNativeModScan;
            ModManager.OnReorder += OnNativeModReorder;
            ModManager.OnModStatusChanged += OnNativeModStatusChanged;
        }

        private void EnableModules()
        {
            folderUIManager?.Enable();
            dragDropManager?.Enable();
            inputHandler?.Enable();
			StartCoroutine(ImmediateRefresh());
        }
		
private System.Collections.IEnumerator ImmediateRefresh()
{
    // 等待一帧确保UI完全初始化
    yield return null;
    
    if (folderUIManager != null && IsModManagerActive())
    {
        folderUIManager.RefreshUI();
        Log("立即刷新文件夹UI");
    }
}

        private void DisableModules()
        {
            folderUIManager?.Disable();
            dragDropManager?.Disable();
            inputHandler?.Disable();
        }

        private void CleanupModules()
        {
            Log("清理模块资源...");

            // 断开事件连接
            if (folderSystem != null)
            {
                folderSystem.OnFoldersChanged -= folderUIManager.RefreshUI;
                folderSystem.OnFolderStructureChanged -= folderUIManager.OnFolderStructureChanged;
            }

            // 断开原生Mod事件连接
            ModManager.OnScan -= OnNativeModScan;
            ModManager.OnReorder -= OnNativeModReorder;
            ModManager.OnModStatusChanged -= OnNativeModStatusChanged;

            folderUIManager?.Cleanup();
            dragDropManager?.Cleanup();
            inputHandler?.Cleanup();

            // 关闭日志
            if (logWriter != null)
            {
                logWriter.Close();
                logWriter = null;
            }
        }
        #endregion

        #region 原生Mod事件处理
        private void OnNativeModScan(List<ModInfo> modInfos)
        {
            // 关键：在原生扫描完成后，延迟一帧执行我们的UI刷新
            // 这样确保原生的Refresh()已经执行完毕
            StartCoroutine(RefreshAfterNativeUI());
            Log($"原生Mod扫描完成 - 共{modInfos.Count}个Mod，准备刷新文件夹UI");
        }

        private void OnNativeModReorder()
        {
            StartCoroutine(RefreshAfterNativeUI());
            Log("原生Mod重新排序 - 准备刷新文件夹UI");
        }

        private void OnNativeModStatusChanged()
        {
            StartCoroutine(RefreshAfterNativeUI());
            Log("原生Mod状态改变 - 准备刷新文件夹UI");
        }

        private System.Collections.IEnumerator RefreshAfterNativeUI()
        {
            // 等待一帧，确保原生的UI刷新完成
            yield return null;
            
            // 现在安全地执行我们的文件夹UI刷新
            if (folderUIManager != null && IsModManagerActive())
            {
                folderUIManager.RefreshUI();
                Log("文件夹UI刷新完成（在原生UI刷新之后）");
            }
        }
        #endregion

        #region 公共接口 - 供其他模块调用
		public void NotifyModManagerRefresh()
		{
			// 通知原生mod管理器刷新
			if (ModManager.Instance != null)
			{
				ModManager.Rescan();
				var modManagerUI = UnityEngine.Object.FindObjectOfType<ModManagerUI>();
				if (modManagerUI != null)
				{
					// 使用反射调用私有Refresh方法
					var refreshMethod = typeof(ModManagerUI).GetMethod("Refresh", 
						System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
					refreshMethod?.Invoke(modManagerUI, null);
				}
			}
		}

        public bool IsModManagerActive()
        {
            var modManagerUI = UnityEngine.Object.FindObjectOfType<ModManagerUI>();
            return modManagerUI != null && modManagerUI.gameObject.activeInHierarchy;
        }
        #endregion

        #region 日志系统
        private void CheckDebugFile()
        {
            try
            {
                string modDirectory = Path.GetDirectoryName(GetType().Assembly.Location);
                string debugFilePath = Path.Combine(modDirectory ?? Application.persistentDataPath, DEBUG_FILE_NAME);
                enableLogging = File.Exists(debugFilePath);
                
                if (enableLogging)
                {
                    Debug.Log($"[{MOD_NAME}] Debug logging enabled via {debugFilePath}");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{MOD_NAME}] Failed to check debug file: {e.Message}");
                enableLogging = false;
            }
        }

        private void InitializeLogging()
        {
            if (!enableLogging) return;
            
            try
            {
                string modDirectory = Path.GetDirectoryName(GetType().Assembly.Location);
                string logDirectory = modDirectory ?? Application.persistentDataPath;
                
                logFilePath = Path.Combine(logDirectory, $"{MOD_NAME}_{DateTime.Now:yyyyMMdd_HHmmss}.log");
                logWriter = new StreamWriter(logFilePath, true);
                logWriter.AutoFlush = true;
                
                Log("=== 文件夹分类系统初始化 ===");
            }
            catch (Exception e)
            {
                Debug.LogError($"[{MOD_NAME}] Failed to initialize logging: {e.Message}");
            }
        }

        public void Log(string message)
        {
            if (!enableLogging) return;
            
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string logMessage = $"[{timestamp}] [{MOD_NAME}] {message}";
            
            if (logWriter != null)
            {
                logWriter.WriteLine(logMessage);
            }
            Debug.Log(logMessage);
        }

        public void LogError(string message)
        {
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string logMessage = $"[{timestamp}] [{MOD_NAME}] ERROR: {message}";
            
            if (logWriter != null)
            {
                logWriter.WriteLine(logMessage);
            }
            Debug.LogError(logMessage);
        }
        #endregion
    }
}