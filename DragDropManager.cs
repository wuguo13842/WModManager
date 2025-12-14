using System;
using System.Collections.Generic;
using System.Linq;
using Duckov.Modding;
using Duckov.Modding.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WModManager
{
    public class DragDropManager
    {
        private ModBehaviour modBehaviour;
        private FolderSystem folderSystem;
        private InputHandler inputHandler;
        private FolderUIManager uiManager;

        // 拖放状态
        private bool isDragging = false;
        private DragType currentDragType;
        private List<string> draggedItems = new List<string>();
        private Vector2 dragStartPosition;
        private GameObject dragVisual;

        // 引用
        private ModManagerUI modManagerUI;

        public enum DragType
        {
            None,
            Mods,
            Folder
        }

        // 事件
        public event Action<List<string>, Vector2> OnDragOperation;
        public event Action<List<string>, string> OnDropOperation;

        public void Initialize(ModBehaviour behaviour, FolderSystem system, InputHandler input)
        {
            modBehaviour = behaviour;
            folderSystem = system;
            inputHandler = input;
            
            FindModManagerUI();
            modBehaviour.Log("拖放管理器初始化完成");
        }

        public void SetUIManager(FolderUIManager uiManager)
        {
            this.uiManager = uiManager;
        }

        public void Enable()
        {
            modBehaviour.Log("拖放管理器已启用");
        }

        public void Disable()
        {
            if (isDragging)
            {
                EndDrag(true);
            }
            modBehaviour.Log("拖放管理器已禁用");
        }

        public void Cleanup()
        {
            Disable();
            
            if (dragVisual != null)
            {
                UnityEngine.Object.Destroy(dragVisual);
                dragVisual = null;
            }
        }

        public void Update()
        {
            if (isDragging)
            {
                UpdateDragVisual();
                CheckDropTargets();
            }
        }

        #region 拖放操作
        public bool StartModDrag(List<string> modNames, Vector2 startPosition)
        {
            if (isDragging || modNames.Count == 0) return false;

            currentDragType = DragType.Mods;
            draggedItems = new List<string>(modNames);
            dragStartPosition = startPosition;
            isDragging = true;

            CreateDragVisual();
            OnDragOperation?.Invoke(draggedItems, startPosition);

            modBehaviour.Log($"开始拖放 {modNames.Count} 个MOD");
            return true;
        }

        public bool StartFolderDrag(string folderId, Vector2 startPosition)
        {
            if (isDragging) return false;

            currentDragType = DragType.Folder;
            draggedItems = new List<string> { folderId };
            dragStartPosition = startPosition;
            isDragging = true;

            CreateDragVisual();
            modBehaviour.Log($"开始拖放文件夹");
            return true;
        }

        public void EndDrag(bool cancelled = false)
        {
            if (!isDragging) return;

            if (!cancelled)
            {
                ProcessDrop();
            }

            CleanupDrag();
            modBehaviour.Log("拖放操作结束");
        }

        private void CleanupDrag()
        {
            ClearAllDropHighlights();

            if (dragVisual != null)
            {
                UnityEngine.Object.Destroy(dragVisual);
                dragVisual = null;
            }

            draggedItems.Clear();
            isDragging = false;
            currentDragType = DragType.None;
        }
        #endregion

        #region 视觉反馈
        private void CreateDragVisual()
        {
            var canvas = GetTopmostCanvas();
            if (canvas == null) return;

            dragVisual = new GameObject("DragVisual");
            dragVisual.transform.SetParent(canvas.transform, false);

            var rectTransform = dragVisual.AddComponent<RectTransform>();
            rectTransform.sizeDelta = new Vector2(200, 60);

            var image = dragVisual.AddComponent<Image>();
            image.color = new Color(0.5f, 0.5f, 0.8f, 0.7f);
            image.raycastTarget = false;

            var text = dragVisual.AddComponent<TMPro.TextMeshProUGUI>();
            text.text = GetDragVisualText();
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.fontSize = 14;
            text.raycastTarget = false;

            rectTransform.position = dragStartPosition;
        }

        private string GetDragVisualText()
        {
            switch (currentDragType)
            {
                case DragType.Mods:
                    return $"移动 {draggedItems.Count} 个MOD";
                case DragType.Folder:
                    var folder = folderSystem.GetFolder(draggedItems[0]);
                    return $"移动文件夹: {folder?.folderName}";
                default:
                    return "拖放";
            }
        }

        private void UpdateDragVisual()
        {
            if (dragVisual == null) return;

            if (UnityEngine.InputSystem.Mouse.current != null)
            {
                var mousePos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                dragVisual.transform.position = mousePos;
            }
        }
        #endregion

        #region 掉落目标检测
        private void CheckDropTargets()
        {
            ClearAllDropHighlights();

            var dropTarget = FindDropTargetUnderMouse();
            if (dropTarget != null && CanDropOnTarget(dropTarget))
            {
                HighlightDropTarget(dropTarget);
            }
        }

        private string FindDropTargetUnderMouse()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return null;

            var pointerData = new PointerEventData(eventSystem)
            {
                position = UnityEngine.InputSystem.Mouse.current.position.ReadValue()
            };

            var results = new List<RaycastResult>();
            eventSystem.RaycastAll(pointerData, results);

            foreach (var result in results)
            {
                var folderEntry = result.gameObject.GetComponent<FolderEntry>();
                if (folderEntry != null && folderEntry.CanAcceptDrop())
                {
                    return folderEntry.GetFolderId();
                }
            }

            if (IsOverModListArea(pointerData.position))
            {
                return folderSystem.GetRootFolderId();
            }

            return null;
        }

        private bool CanDropOnTarget(string targetFolderId)
        {
            if (string.IsNullOrEmpty(targetFolderId)) return false;

            if (currentDragType == DragType.Folder)
            {
                var draggedFolderId = draggedItems[0];
                if (draggedFolderId == targetFolderId) return false;

                if (IsChildFolder(targetFolderId, draggedFolderId)) return false;
            }

            return true;
        }

        private bool IsChildFolder(string potentialChildId, string parentId)
        {
            var current = folderSystem.GetFolder(potentialChildId);
            while (current != null && !string.IsNullOrEmpty(current.parentFolderId))
            {
                if (current.parentFolderId == parentId) return true;
                current = folderSystem.GetFolder(current.parentFolderId);
            }
            return false;
        }

        private bool IsOverModListArea(Vector2 screenPos)
        {
            if (modManagerUI == null) return false;

            var rectTransform = modManagerUI.transform as RectTransform;
            if (rectTransform == null) return false;

            return RectTransformUtility.RectangleContainsScreenPoint(rectTransform, screenPos);
        }
        #endregion

        #region 高亮管理
        public void HighlightFolderForDrop(string folderId, bool highlight)
        {
            uiManager?.HighlightFolderForDrop(folderId, highlight);
        }

        public void ClearAllDropHighlights()
        {
            uiManager?.ClearAllDropHighlights();
        }

        private void HighlightDropTarget(string folderId)
        {
            HighlightFolderForDrop(folderId, true);
        }
        #endregion

        #region 掉落处理
        private void ProcessDrop()
        {
            var dropTarget = FindDropTargetUnderMouse();
            if (dropTarget != null && CanDropOnTarget(dropTarget))
            {
                ExecuteDrop(dropTarget);
            }
        }

        private void ExecuteDrop(string targetFolderId)
        {
            switch (currentDragType)
            {
                case DragType.Mods:
                    MoveModsToFolder(draggedItems, targetFolderId);
                    break;
                case DragType.Folder:
                    MoveFolderToFolder(draggedItems[0], targetFolderId);
                    break;
            }

            OnDropOperation?.Invoke(draggedItems, targetFolderId);
        }

        private void MoveModsToFolder(List<string> modNames, string targetFolderId)
        {
            foreach (var modName in modNames)
            {
                folderSystem.AddModToFolder(modName, targetFolderId);
            }
            modBehaviour.Log($"将 {modNames.Count} 个MOD移动到文件夹");
        }

        private void MoveFolderToFolder(string folderId, string targetFolderId)
        {
            var folder = folderSystem.GetFolder(folderId);
            if (folder != null)
            {
                folder.parentFolderId = targetFolderId;
                folder.modifiedTime = DateTime.Now;
                folderSystem.SaveData();
                modBehaviour.Log($"移动文件夹 {folder.folderName} 到目标文件夹");
            }
        }
        #endregion

        #region 工具方法
        private Canvas GetTopmostCanvas()
        {
            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
            Canvas topCanvas = null;
            int highestSortOrder = int.MinValue;

            foreach (var canvas in canvases)
            {
                if (canvas.sortingOrder > highestSortOrder)
                {
                    highestSortOrder = canvas.sortingOrder;
                    topCanvas = canvas;
                }
            }

            return topCanvas;
        }

        private void FindModManagerUI()
        {
            modManagerUI = UnityEngine.Object.FindObjectOfType<ModManagerUI>();
        }

        public void OnMultiSelectModifierChanged(bool isActive)
        {
            // 多选模式改变时的处理
            modBehaviour.Log($"多选模式状态改变: {isActive}");
        }
        #endregion
    }
}
