package com.dev.dockcore.sdui.models

import com.dev.dockcore.common.extensions.isAsciiDigitsOnly
import com.dev.dockcore.sdui.serialization.SduiVersionSerializer
import kotlinx.serialization.Serializable

/**
 * 4-component SDUI contract version (`major.minor.build.revision`), mirroring C# `System.Version`.
 */
@Serializable(with = SduiVersionSerializer::class)
data class SduiVersion(
    val major: Int,
    val minor: Int,
    val build: Int,
    val revision: Int,
) : Comparable<SduiVersion> {
    init {
        require(value = major >= 0) { "Version major component must be non-negative: $major" }
        require(value = minor >= 0) { "Version minor component must be non-negative: $minor" }
        require(value = build >= 0) { "Version build component must be non-negative: $build" }
        require(value = revision >= 0) { "Version revision component must be non-negative: $revision" }
    }

    override fun compareTo(other: SduiVersion): Int {
        val majorDiff: Int = major.compareTo(other = other.major)
        if (majorDiff != 0) {
            return majorDiff
        }
        val minorDiff: Int = minor.compareTo(other = other.minor)
        if (minorDiff != 0) {
            return minorDiff
        }
        val buildDiff: Int = build.compareTo(other = other.build)
        if (buildDiff != 0) {
            return buildDiff
        }
        return revision.compareTo(other = other.revision)
    }

    override fun toString(): String = "$major.$minor.$build.$revision"

    companion object {
        private const val COMPONENT_COUNT: Int = 4

        fun parse(raw: String): SduiVersion {
            val parts: List<String> = raw.split('.')
            if (parts.size != COMPONENT_COUNT) {
                throw IllegalArgumentException(
                    "Contract version '$raw' must have four components (e.g. '1.0.0.0').",
                )
            }
            val parsed: List<Int> = parts.map { part: String ->
                if (!part.isAsciiDigitsOnly()) {
                    throw IllegalArgumentException("Invalid contract version '$raw'.")
                }
                part.toIntOrNull()
                    ?: throw IllegalArgumentException("Invalid contract version '$raw'.")
            }
            return SduiVersion(
                major = parsed[0],
                minor = parsed[1],
                build = parsed[2],
                revision = parsed[3],
            )
        }
    }
}
