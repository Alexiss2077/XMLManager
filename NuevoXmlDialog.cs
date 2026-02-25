using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;

namespace XMLManager
{
    internal class NuevoXmlDialog : Form
    {
        // ── Resultado público 
        public string    RutaCompleta => txtRuta.Text.Trim();
        public XDocument Documento    { get; private set; } = new XDocument();

        // ── Plantillas predefinidas 
        private static readonly Dictionary<string, Func<XDocument>> _plantillas = new()
        {
            ["— En blanco —"] = () =>
                new XDocument(new XDeclaration("1.0", "utf-8", "yes"),
                    new XElement("root")),

            ["Configuración de aplicación"] = () =>
                new XDocument(new XDeclaration("1.0", "utf-8", "yes"),
                    new XElement("configuracion",
                        new XElement("base_datos",
                            new XElement("servidor", "localhost"),
                            new XElement("puerto", "1433"),
                            new XElement("nombre", "MiBaseDatos")),
                        new XElement("aplicacion",
                            new XElement("nombre", "MiApp"),
                            new XElement("version", "1.0.0"),
                            new XElement("debug", "false")))),

            ["Catálogo de productos"] = () =>
                new XDocument(new XDeclaration("1.0", "utf-8", "yes"),
                    new XElement("catalogo",
                        new XAttribute("version", "1.0"),
                        new XElement("producto",
                            new XAttribute("id", "P001"),
                            new XAttribute("categoria", "Electrónica"),
                            new XElement("nombre", "Laptop Pro"),
                            new XElement("precio", "18500.00"),
                            new XElement("stock", "25")),
                        new XElement("producto",
                            new XAttribute("id", "P002"),
                            new XAttribute("categoria", "Accesorios"),
                            new XElement("nombre", "Mouse Inalámbrico"),
                            new XElement("precio", "450.00"),
                            new XElement("stock", "150")))),

            ["Lista de personas"] = () =>
                new XDocument(new XDeclaration("1.0", "utf-8", "yes"),
                    new XElement("personas",
                        new XElement("persona",
                            new XAttribute("id", "1"),
                            new XElement("nombre", "Ana García"),
                            new XElement("email", "ana@email.com"),
                            new XElement("telefono", "555-0001")),
                        new XElement("persona",
                            new XAttribute("id", "2"),
                            new XElement("nombre", "Luis Martínez"),
                            new XElement("email", "luis@email.com"),
                            new XElement("telefono", "555-0002")))),
        };

        // ── Controles 
        private TextBox   txtRuta        = null!;
        private Button    btnExaminar    = null!;
        private ComboBox  cboPlantilla   = null!;
        private RichTextBox txtPreview   = null!;
        private Button    btnAceptar     = null!;
        private Button    btnCancelar    = null!;

        public NuevoXmlDialog() { BuildUI(); }

        private void BuildUI()
        {
            this.Text            = "Nuevo archivo XML";
            this.Size            = new System.Drawing.Size(640, 540);
            this.MinimumSize     = new System.Drawing.Size(580, 480);
            this.StartPosition   = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox     = false;
            this.Font            = new System.Drawing.Font("Segoe UI", 9.5f);
            this.BackColor       = System.Drawing.Color.White;

            // Título
            var lblTitulo = new Label
            {
                Text      = "Crear nuevo archivo XML",
                Font      = new System.Drawing.Font("Segoe UI", 12f, System.Drawing.FontStyle.Bold),
                ForeColor = System.Drawing.Color.FromArgb(50, 70, 140),
                Dock      = DockStyle.Top, Height = 42,
                Padding   = new Padding(14, 12, 0, 0)
            };

            // Ruta
            var grpRuta = new GroupBox { Text = "Ubicación del archivo", Dock = DockStyle.Top, Height = 62, Padding = new Padding(8, 4, 8, 4) };
            txtRuta     = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Ej: C:\\Proyectos\\datos.xml" };
            btnExaminar = new Button  { Text = "...", Dock = DockStyle.Right, Width = 40, FlatStyle = FlatStyle.Flat };
            btnExaminar.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(180, 180, 210);
            btnExaminar.Click += BtnExaminar_Click;
            var pRuta = new Panel { Dock = DockStyle.Fill };
            pRuta.Controls.Add(txtRuta);
            pRuta.Controls.Add(btnExaminar);
            grpRuta.Controls.Add(pRuta);

            // Plantilla
            var grpPlantilla = new GroupBox { Text = "Plantilla de contenido", Dock = DockStyle.Top, Height = 60, Padding = new Padding(8, 4, 8, 4) };
            cboPlantilla = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var k in _plantillas.Keys) cboPlantilla.Items.Add(k);
            cboPlantilla.SelectedIndex = 0;
            cboPlantilla.SelectedIndexChanged += (s, e) => ActualizarPreview();
            grpPlantilla.Controls.Add(cboPlantilla);

            // Preview
            var grpPreview = new GroupBox { Text = "Vista previa del XML", Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4) };
            txtPreview = new RichTextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true,
                Font = new System.Drawing.Font("Consolas", 9f),
                BackColor = System.Drawing.Color.FromArgb(30, 30, 50),
                ForeColor = System.Drawing.Color.FromArgb(180, 220, 255),
                ScrollBars = RichTextBoxScrollBars.Both, WordWrap = false
            };
            grpPreview.Controls.Add(txtPreview);

            // Botones
            btnAceptar  = new Button { Text = "Crear archivo", Width = 130, Height = 34, DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, BackColor = System.Drawing.Color.FromArgb(50, 90, 180), ForeColor = System.Drawing.Color.White };
            btnCancelar = new Button { Text = "Cancelar",      Width = 90,  Height = 34, DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat };
            btnAceptar.FlatAppearance.BorderSize  = 0;
            btnCancelar.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(180, 180, 200);

            btnAceptar.Click += BtnAceptar_Click;
            this.AcceptButton = btnAceptar;
            this.CancelButton = btnCancelar;

            var panelOk = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(10, 6, 10, 6)
            };
            panelOk.Controls.AddRange(new Control[] { btnCancelar, btnAceptar });

            this.Controls.Add(grpPreview);
            this.Controls.Add(grpPlantilla);
            this.Controls.Add(grpRuta);
            this.Controls.Add(lblTitulo);
            this.Controls.Add(panelOk);

            ActualizarPreview();
        }

        private void ActualizarPreview()
        {
            if (cboPlantilla.SelectedItem is not string key) return;
            var doc = _plantillas[key]();
            var sb  = new System.Text.StringBuilder();
            var settings = new XmlWriterSettings { Indent = true, IndentChars = "  " };
            using (var w = XmlWriter.Create(sb, settings)) doc.Save(w);
            txtPreview.Text = sb.ToString();
        }

        private void BtnExaminar_Click(object? s, EventArgs e)
        {
            using var dlg = new SaveFileDialog
            {
                Title    = "Guardar nuevo XML",
                Filter   = "Archivos XML (*.xml)|*.xml",
                FileName = "nuevo_archivo.xml"
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                txtRuta.Text = dlg.FileName;
        }

        private void BtnAceptar_Click(object? s, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtRuta.Text))
            { MessageBox.Show("Elige una ruta de archivo.", "Falta información", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            if (!txtRuta.Text.Trim().EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            { MessageBox.Show("El archivo debe tener extensión .xml", "Extensión inválida", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            string key = cboPlantilla.SelectedItem?.ToString() ?? "— En blanco —";
            Documento = _plantillas.ContainsKey(key) ? _plantillas[key]() : _plantillas["— En blanco —"]();

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
