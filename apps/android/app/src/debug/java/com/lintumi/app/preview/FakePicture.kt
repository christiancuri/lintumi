package com.lintumi.app.preview

import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.Path
import android.net.Uri
import java.io.File
import java.io.IOException

/** Draws a small landscape, so picture messages can be shown without a real photo. */
internal object FakePicture {
    fun create(context: Context): Uri? = try {
        val file = File(context.cacheDir, "preview-lake.png")
        if (!file.exists()) file.outputStream().use { draw().compress(Bitmap.CompressFormat.PNG, 100, it) }
        Uri.fromFile(file)
    } catch (_: IOException) {
        null
    }

    private fun draw(): Bitmap {
        val bitmap = Bitmap.createBitmap(960, 720, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(bitmap)
        val paint = Paint(Paint.ANTI_ALIAS_FLAG)
        fun area(color: Long, vararg points: Float) {
            paint.color = color.toInt()
            val path = Path().apply {
                moveTo(points[0], points[1])
                for (i in 2 until points.size step 2) lineTo(points[i], points[i + 1])
                close()
            }
            canvas.drawPath(path, paint)
        }
        canvas.drawColor(0xFFBFE0EA.toInt())
        paint.color = 0xFFFFE2A8.toInt()
        canvas.drawCircle(700f, 170f, 60f, paint)
        area(0xFF6E94A3, 0f, 430f, 230f, 170f, 430f, 400f, 640f, 230f, 960f, 430f)
        area(0xFF3F6B62, 0f, 440f, 300f, 340f, 620f, 430f, 960f, 350f, 960f, 460f, 0f, 460f)
        area(0xFF4E93A8, 0f, 450f, 960f, 450f, 960f, 720f, 0f, 720f)
        return bitmap
    }
}
