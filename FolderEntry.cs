using System;
using System.IO;
using Duckov.Modding.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace WModManager
{
    public class FolderEntry : MonoBehaviour
    {
        // 数据引用
        private FolderUIManager uiManager;
        private ModBehaviour modBehaviour;
        private FolderData folderData;
        private FolderSystem folderSystem;
        
        // UI组件
        private TextMeshProUGUI mainTitleText;    // textTitle - 主要标题
        private TextMeshProUGUI secondaryText;    // textName - 次要文本
        private TextMeshProUGUI descriptionText;  // textDescription - 描述文本
        private RawImage previewImage;           // preview - 预览图
        
        private void Start()
        {
            Initialize();
        }

        public void Setup(FolderUIManager manager, ModBehaviour modBehaviour, FolderData data, FolderSystem system)
        {
            uiManager = manager;
            this.modBehaviour = modBehaviour;
            folderData = data;
            folderSystem = system;
            
            Initialize();
        }

        private void Initialize()
        {
            FindUIComponents();
            UpdateUIDisplay();
            HideUnwantedElements();
            AddFolderActionButtons();
        }

        private void FindUIComponents()
        {
            // 获取所有文本组件
            var allTexts = GetComponentsInChildren<TextMeshProUGUI>(true);
            
            if (allTexts.Length >= 3)
            {
                TextMeshProUGUI largestText = null;
                TextMeshProUGUI mediumText = null;
                TextMeshProUGUI smallestText = null;
                
                foreach (var text in allTexts)
                {
                    if (largestText == null || text.fontSize > largestText.fontSize)
                        largestText = text;
                    
                    if (text.fontSize > 12 && text.fontSize < 16 && mediumText == null)
                        mediumText = text;
                        
                    if (text.fontSize <= 12 && smallestText == null)
                        smallestText = text;
                }
                
                mainTitleText = largestText;
                secondaryText = mediumText ?? (allTexts.Length > 1 ? allTexts[1] : null);
                descriptionText = smallestText ?? (allTexts.Length > 2 ? allTexts[2] : null);
            }
            else if (allTexts.Length > 0)
            {
                mainTitleText = allTexts[0];
                if (allTexts.Length > 1) secondaryText = allTexts[1];
                if (allTexts.Length > 2) descriptionText = allTexts[2];
            }
            
            // 查找预览图
            var allImages = GetComponentsInChildren<RawImage>(true);
            foreach (var image in allImages)
            {
                if (previewImage == null || 
                    image.rectTransform.sizeDelta.x > previewImage.rectTransform.sizeDelta.x)
                {
                    previewImage = image;
                }
            }
        }

        private void UpdateUIDisplay()
        {
            // 更新主要标题
            if (mainTitleText != null)
            {
                mainTitleText.text = "TitleText_主标题文本";
                mainTitleText.fontSize = 16;
                mainTitleText.fontStyle = FontStyles.Bold;
                mainTitleText.color = Color.white;
            }
            
            // 更新次要文本
            if (secondaryText != null)
            {
                secondaryText.text = "NameText_名称文本";
                secondaryText.fontSize = 14;
                secondaryText.color = new Color(0.7f, 0.7f, 0.7f, 1f);
            }
            
            // 更新描述文本
            if (descriptionText != null)
            {
                descriptionText.text = "DescriptionText_描述文本";
                descriptionText.fontSize = 12;
                descriptionText.color = new Color(0.5f, 0.5f, 0.5f, 1f);
            }
            
            // 更新预览图 - 只加载folder.png
            if (previewImage != null)
            {
                Texture2D folderTexture = LoadFolderTexture();
                
                if (folderTexture != null)
                {
                    previewImage.texture = folderTexture;
                    previewImage.gameObject.SetActive(true);
                    // 让RawImage的Aspect Mode自动处理尺寸
                }
                else
                {
                    previewImage.gameObject.SetActive(false);
                }
            }
        }

        private Texture2D LoadFolderTexture()
        {
            try
            {
                // 获取mod根目录
                string modDirectory = Path.GetDirectoryName(GetType().Assembly.Location);
                if (string.IsNullOrEmpty(modDirectory))
                {
                    modDirectory = Application.persistentDataPath;
                }
                
                // 构建folder.png路径
                string folderIconPath = Path.Combine(modDirectory, "folder.png");
                
                if (File.Exists(folderIconPath))
                {
                    // 使用与原生ModManager相同的方式加载图片
                    byte[] fileData = File.ReadAllBytes(folderIconPath);
                    Texture2D texture = new Texture2D(2, 2);
                    
                    if (texture.LoadImage(fileData))
                    {
                        return texture; // 保持原图尺寸
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(texture);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"加载folder.png失败: {e.Message}");
            }
            
            return null; // 没有folder.png就返回null
        }

        private void HideUnwantedElements()
        {
            var allTransforms = GetComponentsInChildren<Transform>(true);
            foreach (var transform in allTransforms)
            {
                var name = transform.name.ToLower();
                if (name.Contains("steam") || 
                    name.Contains("indicator") || 
                    name.Contains("upload") ||
                    name.Contains("failed"))
                {
                    transform.gameObject.SetActive(false);
                }
            }
        }

        private void AddFolderActionButtons()
        {
            var buttonsContainer = new GameObject("FolderActionButtons");
            buttonsContainer.transform.SetParent(transform, false);
            
            var containerRect = buttonsContainer.AddComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0.8f, 0.5f);
            containerRect.anchorMax = new Vector2(1f, 0.5f);
            containerRect.pivot = new Vector2(1f, 0.5f);
            containerRect.sizeDelta = new Vector2(150, 30);
            containerRect.anchoredPosition = new Vector2(-10, 0);
            
            var enterButton = CreateButton(buttonsContainer.transform, "进入", new Vector2(-110, 0));
            enterButton.onClick.AddListener(() => {
                uiManager?.EnterFolder(folderData.folderId);
            });
            
            var deleteButton = CreateButton(buttonsContainer.transform, "删除", new Vector2(-70, 0));
            deleteButton.onClick.AddListener(() => {
                uiManager?.OnDeleteFolder(folderData.folderId);
            });
            
            var renameButton = CreateButton(buttonsContainer.transform, "重命名", new Vector2(-20, 0));
            renameButton.onClick.AddListener(() => {
                uiManager?.OnRenameFolder(folderData.folderId);
            });
        }

        private Button CreateButton(Transform parent, string buttonText, Vector2 position)
        {
            var buttonObj = new GameObject(buttonText + "Button");
            buttonObj.transform.SetParent(parent, false);
            
            var rectTransform = buttonObj.AddComponent<RectTransform>();
            rectTransform.anchorMin = new Vector2(0, 0);
            rectTransform.anchorMax = new Vector2(0, 0);
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
            rectTransform.sizeDelta = new Vector2(40, 25);
            rectTransform.anchoredPosition = position;
            
            var button = buttonObj.AddComponent<Button>();
            var image = buttonObj.AddComponent<Image>();
            image.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
            
            var colors = button.colors;
            colors.normalColor = new Color(0.2f, 0.2f, 0.2f, 0.8f);
            colors.highlightedColor = new Color(0.3f, 0.3f, 0.3f, 0.9f);
            colors.pressedColor = new Color(0.4f, 0.4f, 0.4f, 1f);
            button.colors = colors;
            
            var textObj = new GameObject("Text");
            textObj.transform.SetParent(buttonObj.transform, false);
            
            var textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;
            
            var text = textObj.AddComponent<TextMeshProUGUI>();
            text.text = buttonText;
            text.fontSize = 9;
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.color = Color.white;
            
            return button;
        }

        public void RefreshUI()
        {
            UpdateUIDisplay();
        }

        public string GetFolderId()
        {
            return folderData?.folderId;
        }

        public string GetFolderName()
        {
            return folderData?.folderName;
        }

        public void SetAsTopFolder(Action onClickHandler)
        {
            if (mainTitleText != null)
            {
                mainTitleText.text = "📁 文件夹导航";
            }
            
            var button = GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => onClickHandler?.Invoke());
            }
        }
        
        #region 拖放支持方法
        public void SetDropHighlight(bool highlight)
        {
            var image = GetComponent<Image>();
            if (image != null)
            {
                image.color = highlight ? new Color(0.8f, 0.9f, 1.0f, 0.3f) : Color.white;
            }
        }

        public bool CanAcceptDrop()
        {
            return true;
        }

        public void SetSelected(bool selected)
        {
        }

        public bool IsSelected()
        {
            return false;
        }

        public void NotifyModsChanged()
        {
            RefreshUI();
        }
        #endregion

        #region 其他需要的方法
        public FolderData GetFolderData()
        {
            return folderData;
        }

        public GameObject GetDropHighlight()
        {
            return null;
        }
        #endregion
    }
}