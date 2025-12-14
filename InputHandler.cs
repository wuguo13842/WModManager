using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WModManager
{
    public class InputHandler
    {
        private ModBehaviour modBehaviour;

        // 输入状态
        private bool shiftPressed = false;
        private bool ctrlPressed = false;
        private bool leftMousePressed = false;
        private bool rightMousePressed = false;

        // 多选状态
        private bool multiSelectEnabled = false;

        // 事件
        public event Action<bool> OnMultiSelectModifierChanged;
        public event Action OnMultiSelectBegin;
        public event Action OnMultiSelectEnd;
        public event Action OnDragBegin;
        public event Action OnDragEnd;

        public void Initialize(ModBehaviour behaviour)
        {
            modBehaviour = behaviour;
            modBehaviour.Log("输入处理器初始化完成");
        }

        public void Enable()
        {
            modBehaviour.Log("输入处理器已启用");
        }

        public void Disable()
        {
            modBehaviour.Log("输入处理器已禁用");
        }

        public void Cleanup()
        {
            Disable();
        }

        public void Update()
        {
            UpdateInputStates();
        }

        #region 输入状态更新
        private void UpdateInputStates()
        {
            UpdateModifierKeys();
            UpdateMouseButtons();
            CheckForInputActions();
        }

        private void UpdateModifierKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            bool newShift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            bool newCtrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;

            if (newShift != shiftPressed || newCtrl != ctrlPressed)
            {
                shiftPressed = newShift;
                ctrlPressed = newCtrl;

                bool newMultiSelect = shiftPressed || ctrlPressed;
                if (newMultiSelect != multiSelectEnabled)
                {
                    multiSelectEnabled = newMultiSelect;
                    OnMultiSelectModifierChanged?.Invoke(multiSelectEnabled);

                    if (multiSelectEnabled)
                    {
                        OnMultiSelectBegin?.Invoke();
                        modBehaviour.Log("多选模式激活");
                    }
                    else
                    {
                        OnMultiSelectEnd?.Invoke();
                        modBehaviour.Log("多选模式关闭");
                    }
                }
            }
        }

        private void UpdateMouseButtons()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            bool newLeftMouse = mouse.leftButton.isPressed;
            bool newRightMouse = mouse.rightButton.isPressed;

            if (newLeftMouse != leftMousePressed)
            {
                leftMousePressed = newLeftMouse;
                
                if (leftMousePressed)
                {
                    OnLeftMouseDown();
                }
                else
                {
                    OnLeftMouseUp();
                }
            }

            if (newRightMouse != rightMousePressed)
            {
                rightMousePressed = newRightMouse;
                
                if (rightMousePressed)
                {
                    OnRightMouseDown();
                }
                else
                {
                    OnRightMouseUp();
                }
            }
        }

        private void CheckForInputActions()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.enterKey.wasPressedThisFrame)
            {
                OnEnterPressed();
            }

            if (keyboard.deleteKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame)
            {
                OnDeletePressed();
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                OnEscapePressed();
            }
        }
        #endregion

        #region 鼠标事件处理
        private void OnLeftMouseDown()
        {
            // 处理左键按下 - 开始选择或拖放
            OnDragBegin?.Invoke();
            modBehaviour.Log("左键按下 - 开始拖放操作");
        }

        private void OnLeftMouseUp()
        {
            // 处理左键释放 - 结束选择或拖放
            OnDragEnd?.Invoke();
            modBehaviour.Log("左键释放 - 结束拖放操作");
        }

        private void OnRightMouseDown()
        {
            // 处理右键按下 - 显示上下文菜单
            modBehaviour.Log("右键按下 - 显示上下文菜单");
        }

        private void OnRightMouseUp()
        {
            // 处理右键释放
            modBehaviour.Log("右键释放");
        }
        #endregion

        #region 键盘事件处理
        private void OnEnterPressed()
        {
            // 回车键处理 - 确认重命名等
            modBehaviour.Log("回车键按下");
        }

        private void OnDeletePressed()
        {
            // 删除键处理 - 删除选中的项目
            modBehaviour.Log("删除键按下");
        }

        private void OnEscapePressed()
        {
            // ESC键处理 - 取消当前操作或返回上级
            modBehaviour.Log("ESC键按下");
        }
        #endregion

        #region 公共接口
        public bool IsShiftPressed()
        {
            return shiftPressed;
        }

        public bool IsCtrlPressed()
        {
            return ctrlPressed;
        }

        public bool IsMultiSelectActive()
        {
            return multiSelectEnabled;
        }

        public bool IsLeftMousePressed()
        {
            return leftMousePressed;
        }

        public bool IsRightMousePressed()
        {
            return rightMousePressed;
        }

        public Vector2 GetMousePosition()
        {
            var mouse = Mouse.current;
            return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        }

        public Vector2 GetMouseDelta()
        {
            var mouse = Mouse.current;
            return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
        }
        #endregion

        #region 工具方法
        public bool IsAnyModifierPressed()
        {
            return shiftPressed || ctrlPressed;
        }

        public string GetModifierKeyDescription()
        {
            if (shiftPressed && ctrlPressed) return "Shift+Ctrl";
            if (shiftPressed) return "Shift";
            if (ctrlPressed) return "Ctrl";
            return "";
        }
        #endregion
    }
}