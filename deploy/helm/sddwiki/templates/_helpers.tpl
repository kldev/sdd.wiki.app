{{/* Name of every object: the release name, or <release>-sddwiki when the release is called something else. */}}
{{- define "sddwiki.fullname" -}}
{{- if contains .Chart.Name .Release.Name -}}
{{- .Release.Name | trunc 63 | trimSuffix "-" -}}
{{- else -}}
{{- printf "%s-%s" .Release.Name .Chart.Name | trunc 63 | trimSuffix "-" -}}
{{- end -}}
{{- end -}}

{{- define "sddwiki.selectorLabels" -}}
app.kubernetes.io/name: {{ .Chart.Name }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{- define "sddwiki.labels" -}}
{{ include "sddwiki.selectorLabels" . }}
app.kubernetes.io/version: {{ include "sddwiki.tag" . | quote }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{- end -}}

{{- define "sddwiki.tag" -}}
{{- .Values.image.tag | default .Chart.AppVersion -}}
{{- end -}}

{{- define "sddwiki.image" -}}
{{- printf "%s:%s" .Values.image.repository (include "sddwiki.tag" .) -}}
{{- end -}}

{{/* The Secret with "connection-string" and "owner-password": the existing one, or the one this chart makes. */}}
{{- define "sddwiki.secretName" -}}
{{- if .Values.secret.existingSecret -}}
{{- .Values.secret.existingSecret -}}
{{- else -}}
{{- include "sddwiki.fullname" . -}}
{{- end -}}
{{- end -}}

{{/* Settings both programs read: the database. */}}
{{- define "sddwiki.databaseEnv" -}}
- name: ConnectionStrings__Wiki
  valueFrom:
    secretKeyRef:
      name: {{ include "sddwiki.secretName" . }}
      key: connection-string
- name: Passwords__MinLength
  value: {{ .Values.passwords.minLength | quote }}
{{- end -}}
