@@
     public DictionarySketch Sketch { get; }
     public Button SaveDrawing { get; }
     public Button DiscardDrawing { get; }
+    public Button RecognizeDrawing { get; }
@@
         SaveDrawing = Button("Save", footer, Teal);
         Place((RectTransform)SaveDrawing.transform, Vector2.right, Vector2.right,
             new Vector2(-108, 0), new Vector2(0, 44));
+        RecognizeDrawing = Button("Recognize", footer, Gold);
+        Place((RectTransform)RecognizeDrawing.transform, Vector2.right, Vector2.right,
+            new Vector2(-220, 0), new Vector2(-112, 44));
         DiscardDrawing = Button("Discard", footer, Ink);
         Place((RectTransform)DiscardDrawing.transform, Vector2.right, Vector2.right,
-            new Vector2(-226, 0), new Vector2(-118, 44));
+            new Vector2(-332, 0), new Vector2(-224, 44));
         drawStatus = Text("Drawing status", footer, 19, TextAlignmentOptions.MidlineLeft);
-        Stretch(drawStatus.rectTransform, Vector2.zero, new Vector2(-246, 0));
+        Stretch(drawStatus.rectTransform, Vector2.zero, new Vector2(-340, 0));