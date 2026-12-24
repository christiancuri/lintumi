package com.lintumi.app.ui.settings

import android.annotation.SuppressLint
import android.app.LocaleManager
import android.content.Context
import android.content.res.Configuration
import android.os.Build
import android.os.LocaleList
import androidx.core.content.edit
import com.lintumi.app.core.Language
import com.lintumi.app.ui.format.findActivity

/**
 * The language picked in the app. Android 13 and later keep it themselves. Before that it is
 * saved here, and activities have to pass their context through [wrap].
 */
object AppLanguage {
    private const val PREFS = "language"
    private const val KEY = "tag"

    fun current(context: Context): Language {
        val tag = if (Build.VERSION.SDK_INT >= 33) {
            context.getSystemService(LocaleManager::class.java).applicationLocales.takeIf { !it.isEmpty }?.get(0)?.toLanguageTag()
        } else {
            saved(context)
        }
        return when {
            tag == null -> Language.System
            tag.startsWith("pt") -> Language.Portuguese
            else -> Language.English
        }
    }

    fun set(context: Context, language: Language) {
        if (Build.VERSION.SDK_INT >= 33) {
            context.getSystemService(LocaleManager::class.java).applicationLocales =
                language.tag?.let { LocaleList.forLanguageTags(it) } ?: LocaleList.getEmptyLocaleList()
        } else {
            prefs(context).edit { if (language.tag == null) remove(KEY) else putString(KEY, language.tag) }
            context.findActivity()?.recreate()
        }
    }

    @SuppressLint("AppBundleLocaleChanges") // Needs language splits turned off in build.gradle.kts.
    fun wrap(base: Context): Context {
        if (Build.VERSION.SDK_INT >= 33) return base
        val tag = saved(base) ?: return base
        val configuration = Configuration(base.resources.configuration)
        configuration.setLocales(LocaleList.forLanguageTags(tag))
        return base.createConfigurationContext(configuration)
    }

    private fun prefs(context: Context) = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
    private fun saved(context: Context): String? = prefs(context).getString(KEY, null)
}
