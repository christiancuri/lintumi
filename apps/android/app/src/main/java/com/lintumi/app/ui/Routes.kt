package com.lintumi.app.ui

import kotlinx.serialization.Serializable

@Serializable internal data object SetupRoute
@Serializable internal data object InboxRoute
@Serializable internal data class NewTextRoute(val body: String = "")

/** [addresses] is only needed for a conversation that has no messages yet. */
@Serializable internal data class ThreadRoute(
    val threadId: Long,
    val addresses: List<String> = emptyList(),
    val body: String = "",
    /** Message to scroll to, from a search result. */
    val focus: String = "",
)
@Serializable internal data object DevicesRoute
@Serializable internal data object ConsentRoute
@Serializable internal data class AuthRoute(val register: Boolean)
@Serializable internal data object SettingsRoute
@Serializable internal data class SimRoute(val subscriptionId: Int)
@Serializable internal data object LicensesRoute
