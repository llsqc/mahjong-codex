"""Offline compatibility check for the full Windows lock and its onedir build."""
import cv2
import numpy as np
import windows_capture
from PySide6.QtGui import QImage
from PySide6.QtWidgets import QApplication


def main():
    app = QApplication(["smoke", "-platform", "offscreen"])
    bgr = np.array([[[1, 2, 3]]], dtype=np.uint8)
    rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
    image = QImage(rgb.data, 1, 1, 3, QImage.Format_RGB888)
    if image.pixelColor(0, 0).getRgb() != (3, 2, 1, 255):
        raise RuntimeError("BGR conversion failed")
    if not callable(windows_capture.WindowsCapture):
        raise RuntimeError("missing capture API")
    app.quit()
    print("OK Qt OpenCV NumPy windows_capture (import only)")


if __name__ == "__main__":
    main()
