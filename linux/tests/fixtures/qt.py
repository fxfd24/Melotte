"""An independent second AT-SPI implementation. Local text entry only."""
import os
from PyQt5 import QtCore, QtWidgets

assert os.getenv("ORBIT_TEST_X11") == "1"
app = QtWidgets.QApplication(["AtleyraExampleQt"])
window = QtWidgets.QMainWindow()
window.setWindowTitle("Роман")
body = QtWidgets.QWidget(window)
window.setCentralWidget(body)
layout = QtWidgets.QGridLayout(body)
layout.addWidget(QtWidgets.QLabel("Только локальный пример"), 0, 0, 1, 2)
draft = QtWidgets.QLineEdit()
draft.setAccessibleName("Write a message")
draft.setPlaceholderText("Write a message")
send = QtWidgets.QPushButton("Send")
layout.addWidget(send, 1, 0)
layout.addWidget(draft, 1, 1)
layout.setRowStretch(2, 1)
window.resize(430, 250)
count = 0


def record():
    global count
    count += 1
    print("local attempt", count, draft.text(), flush=True)
    draft.clear()


send.clicked.connect(record)
draft.returnPressed.connect(record)
draft.textChanged.connect(lambda text: print("draft", text, flush=True))
window.show()
window.activateWindow()
draft.setFocus(QtCore.Qt.OtherFocusReason)
print("ready", flush=True)
app.exec_()
