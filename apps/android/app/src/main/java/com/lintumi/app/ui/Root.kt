package com.lintumi.app.ui

import androidx.compose.animation.core.CubicBezierEasing
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInHorizontally
import androidx.compose.animation.slideOutHorizontally
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.navigation.NavDestination.Companion.hasRoute
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.rememberNavController
import androidx.navigation.toRoute
import com.lintumi.app.core.Consent
import com.lintumi.app.core.Services
import com.lintumi.app.ui.components.SystemBarIcons
import com.lintumi.app.ui.compose.NewTextScreen
import com.lintumi.app.ui.conversation.ConversationScreen
import com.lintumi.app.ui.devices.AuthScreen
import com.lintumi.app.ui.devices.DevicesScreen
import com.lintumi.app.ui.inbox.InboxScreen
import com.lintumi.app.ui.settings.LicensesScreen
import com.lintumi.app.ui.settings.SettingsScreen
import com.lintumi.app.ui.settings.SimScreen
import com.lintumi.app.ui.setup.ConsentScreen
import com.lintumi.app.ui.setup.PhoneSetup
import com.lintumi.app.ui.setup.SetupScreen
import com.lintumi.app.ui.setup.SystemPhoneSetup
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

val LocalServices = staticCompositionLocalOf<Services> { error("No services") }
val LocalDrafts = staticCompositionLocalOf<DraftStore> { error("No drafts") }

/** Replaced in previews, which do not hold the SMS role. */
val LocalPhoneSetup = staticCompositionLocalOf<PhoneSetup> { SystemPhoneSetup }

data class ComposeRequest(val addresses: List<String>, val body: String)

@Composable
fun LintumiRoot(
    services: Services,
    openThread: Long?,
    compose: ComposeRequest?,
    /** Previews pass their own, so they never touch the drafts of real conversations. */
    drafts: DraftStore = rememberDrafts(),
    onHandled: () -> Unit,
) {
    LintumiProviders(services, drafts) { Navigation(openThread, compose, onHandled) }
}

@Composable
private fun rememberDrafts(): DraftStore {
    val context = LocalContext.current
    return remember { DraftStore(context) }
}

@Composable
fun LintumiProviders(services: Services, drafts: DraftStore, content: @Composable () -> Unit) {
    val settings by services.settings.settings.collectAsStateWithLifecycle()
    CompositionLocalProvider(LocalServices provides services, LocalDrafts provides drafts) {
        LintumiTheme(settings.theme) {
            SystemBarIcons(darkStatusIcons = !LintumiTheme.colors.isDark)
            Box(Modifier.fillMaxSize().background(LintumiTheme.colors.background)) { content() }
        }
    }
}

@Composable
private fun Navigation(openThread: Long?, compose: ComposeRequest?, onHandled: () -> Unit) {
    val services = LocalServices.current
    val phone = LocalPhoneSetup.current
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val handled by rememberUpdatedState(onHandled)
    val settings by services.settings.settings.collectAsStateWithLifecycle()
    fun answer(agreed: Boolean) {
        scope.launch { services.settings.update { it.copy(consent = Consent.answer(agreed)) } }
    }
    // Outside the navigation, whose saved state could bring back another screen after an update.
    if (!settings.consent.answered) {
        ConsentScreen(::answer)
        return
    }

    val nav = rememberNavController()
    val start: Any = remember { if (settings.setupDone) InboxRoute else SetupRoute }

    LaunchedEffect(settings.setupDone) {
        if (settings.setupDone && nav.currentDestination?.hasRoute<SetupRoute>() == true) {
            nav.navigate(InboxRoute) { popUpTo<SetupRoute> { inclusive = true } }
        }
    }
    // Requests from notifications and other apps wait until setup is done.
    LaunchedEffect(openThread, compose, settings.setupDone) {
        if (!settings.setupDone || (openThread == null && compose == null)) return@LaunchedEffect
        val target: Any = when {
            // The inbox says how to make lintumi the SMS app again.
            !phone.isDefaultSms(context) -> InboxRoute
            openThread != null -> ThreadRoute(openThread)
            compose!!.addresses.isEmpty() -> NewTextRoute(compose.body)
            else -> try {
                ThreadRoute(services.messages.threadFor(compose.addresses), compose.addresses, compose.body)
            } catch (e: CancellationException) {
                throw e
            } catch (_: Exception) {
                // A bad address.
                null
            } ?: InboxRoute
        }
        val shown = nav.currentBackStackEntry?.takeIf { it.destination.hasRoute<ThreadRoute>() }?.toRoute<ThreadRoute>()
        val alreadyOpen = target is ThreadRoute && target.body.isEmpty() && shown?.threadId == target.threadId
        if (target == InboxRoute) {
            nav.popBackStack(InboxRoute, inclusive = false)
        } else if (!alreadyOpen) {
            nav.navigate(target) { popUpTo<InboxRoute>() }
        }
        handled()
    }

    fun openThread(route: ThreadRoute) = nav.navigate(route) { popUpTo<InboxRoute>() }

    val easing = CubicBezierEasing(0.22f, 1f, 0.36f, 1f)
    NavHost(
        navController = nav,
        startDestination = start,
        enterTransition = { slideInHorizontally(tween(240, easing = easing)) { it / 6 } + fadeIn(tween(240)) },
        exitTransition = { fadeOut(tween(180)) },
        popEnterTransition = { fadeIn(tween(240)) },
        popExitTransition = { slideOutHorizontally(tween(240, easing = easing)) { it / 6 } + fadeOut(tween(180)) },
    ) {
        composable<SetupRoute> {
            SetupScreen(onDone = { scope.launch { services.settings.update { it.copy(setupDone = true) } } })
        }
        composable<InboxRoute> {
            InboxScreen(
                onOpen = { threadId, focus -> nav.navigate(ThreadRoute(threadId, focus = focus)) },
                onNew = { nav.navigate(NewTextRoute()) },
                onDevices = { nav.navigate(DevicesRoute) },
                onSettings = { nav.navigate(SettingsRoute) },
            )
        }
        composable<NewTextRoute> { entry ->
            val body = entry.toRoute<NewTextRoute>().body
            NewTextScreen(
                onBack = { nav.navigateUp() },
                onOpen = { threadId, addresses -> openThread(ThreadRoute(threadId, addresses, body)) },
            )
        }
        composable<ThreadRoute> { entry -> ConversationScreen(entry.toRoute(), onBack = { nav.navigateUp() }) }
        composable<DevicesRoute> {
            DevicesScreen(onBack = { nav.navigateUp() }, onAuth = { register -> nav.navigate(AuthRoute(register)) }, onConsent = { nav.navigate(ConsentRoute) })
        }
        composable<ConsentRoute> {
            ConsentScreen(onAnswer = { answer(it); nav.navigateUp() }, onBack = { nav.navigateUp() })
        }
        composable<AuthRoute> { entry ->
            // An account is only for sending texts to other devices, so whoever said no is asked again first.
            if (settings.consent.given) {
                AuthScreen(entry.toRoute<AuthRoute>().register, onBack = { nav.navigateUp() }, onSignedIn = { nav.navigateUp() })
            } else {
                ConsentScreen(onAnswer = { agreed -> answer(agreed); if (!agreed) nav.navigateUp() }, onBack = { nav.navigateUp() })
            }
        }
        composable<SettingsRoute> {
            SettingsScreen(
                onBack = { nav.navigateUp() },
                onAuth = { register -> nav.navigate(AuthRoute(register)) },
                onLicenses = { nav.navigate(LicensesRoute) },
                onSim = { nav.navigate(SimRoute(it)) },
            )
        }
        composable<SimRoute> { entry -> SimScreen(entry.toRoute<SimRoute>().subscriptionId, onBack = { nav.navigateUp() }) }
        composable<LicensesRoute> { LicensesScreen(onBack = { nav.navigateUp() }) }
    }
    // Texts are not shown without the SMS role. The inbox says how to get it back.
    LifecycleResumeEffect(phone) {
        val shown = nav.currentDestination
        val withTexts = shown?.hasRoute<ThreadRoute>() == true || shown?.hasRoute<NewTextRoute>() == true
        if (withTexts && !phone.isDefaultSms(context)) nav.popBackStack(InboxRoute, inclusive = false)
        onPauseOrDispose {}
    }
}
