package com.dev.dockcore.sdui.enums

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
enum class SduiActionRisk {
    @SerialName("safe")
    Safe,

    @SerialName("confirm")
    Confirm,

    @SerialName("biometric")
    Biometric,
}
