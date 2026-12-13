import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'

export interface Option {
  value: string
  label: string
}

/** Select with a plain list of options (Base UI select needs [items] to show the label of the value). */
export function SimpleSelect({ id, label, value, options, onChange, className, placeholder, disabled }: { id?: string; label: string; value: string; options: Option[]; onChange: (v: string) => void; className?: string; placeholder?: string; disabled?: boolean }) {
  return (
    <Select items={options} value={value} disabled={disabled} onValueChange={(v) => onChange((v as string | null) ?? '')}>
      <SelectTrigger id={id} aria-label={label} className={className ?? 'w-full'}>
        <SelectValue placeholder={placeholder} />
      </SelectTrigger>
      <SelectContent>
        {options.map((o) => (
          <SelectItem key={o.value} value={o.value}>
            {o.label}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  )
}
