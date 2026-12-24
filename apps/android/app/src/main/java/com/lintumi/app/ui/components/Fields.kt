package com.lintumi.app.ui.components

import androidx.compose.foundation.border
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Visibility
import androidx.compose.material.icons.outlined.VisibilityOff
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.ui.theme.LintumiTheme

@Composable
fun FormField(
    value: String,
    onChange: (String) -> Unit,
    label: String,
    modifier: Modifier = Modifier,
    keyboard: KeyboardOptions = KeyboardOptions.Default,
    actions: KeyboardActions = KeyboardActions.Default,
    hint: String? = null,
    isError: Boolean = false,
    transformation: VisualTransformation = VisualTransformation.None,
    trailing: (@Composable () -> Unit)? = null,
) {
    val colors = LintumiTheme.colors
    OutlinedTextField(
        value, onChange, modifier.fillMaxWidth(), label = { Text(label) }, singleLine = true, isError = isError,
        supportingText = hint?.let { { Text(it) } }, visualTransformation = transformation, trailingIcon = trailing,
        keyboardOptions = keyboard, keyboardActions = actions, shape = RoundedCornerShape(16.dp),
        colors = OutlinedTextFieldDefaults.colors(
            focusedContainerColor = colors.raised, unfocusedContainerColor = colors.raised, errorContainerColor = colors.raised,
            unfocusedBorderColor = colors.border,
        ),
    )
}

/** [new] tells password managers to offer to create a password instead of filling one in. */
@Composable
fun PasswordField(
    value: String, onChange: (String) -> Unit, new: Boolean, modifier: Modifier = Modifier, isError: Boolean = false, onDone: () -> Unit,
) {
    var visible by remember { mutableStateOf(false) }
    FormField(
        value, onChange, stringResource(R.string.password),
        modifier.semantics { contentType = if (new) ContentType.NewPassword else ContentType.Password },
        KeyboardOptions(keyboardType = KeyboardType.Password, imeAction = ImeAction.Done), KeyboardActions(onDone = { onDone() }),
        hint = if (new) stringResource(R.string.password_rule) else null, isError = isError,
        transformation = if (visible) VisualTransformation.None else PasswordVisualTransformation(),
        trailing = {
            RoundIconButton(
                if (visible) Icons.Outlined.VisibilityOff else Icons.Outlined.Visibility,
                stringResource(if (visible) R.string.password_hide else R.string.password_show), { visible = !visible },
                ink = LintumiTheme.colors.muted,
            )
        },
    )
}
