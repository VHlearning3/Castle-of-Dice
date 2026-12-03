import bpy
import os
import numpy as np


def save_rgb_png(path, rgb_float, flip_y=True):
    """Write an RGB float32 HxWx3 [0..1] array as a PNG using Blender's built-in image writer (no PIL needed)."""
    h, w, _ = rgb_float.shape
    arr = np.flipud(rgb_float) if flip_y else rgb_float
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[..., :3] = np.clip(arr, 0.0, 1.0)
    im = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=False)
    im.pixels.foreach_set(rgba.ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def load_rgb_png(path):
    """Load an image via Blender and return HxWx3 float32 [0..1] top-down array."""
    im = bpy.data.images.load(path, check_existing=True)
    w, h = im.size
    ch = im.channels
    px = np.array(im.pixels[:], dtype=np.float32).reshape((h, w, ch))
    rgb = np.flipud(px[..., :3]).copy()
    bpy.data.images.remove(im)
    return rgb
