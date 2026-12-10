// Copyright (C) 2025 Open Source Robotics Foundation
// SPDX-License-Identifier: Apache-2.0
// The conversion DSL (rename / move / copy / map / add / remove / remove_empty / descendant_name /
// deprecated), driven with hand-written convert documents through Converter.Convert(elem, convertRoot).
// Ported from upstream libsdformat 16.1.0 src/Converter_TEST.cc: the expected outputs are the upstream ones.

using SDFormat;
using static SDFormat.Tests.ConverterTestHelpers;

namespace SDFormat.Tests
{
    public class ConverterDslTests
    {
        private const string Xml =
            "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB></elemA>";

        private const string RepeatedXml =
            "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C' attrEmpty=''>" +
            "<elemD></elemD><elemD attrD='D'></elemD><elemD>D</elemD><elemD>D</elemD><elemD>D</elemD><elemD>D</elemD>" +
            "</elemC></elemB></elemA>";

        private static (Element Doc, List<SdfError> Errors) Apply(string xml, string rule, ParserConfig? config = null)
        {
            var doc = Raw(xml);
            var errors = Converter.Convert(doc, Raw(rule), config);
            return (doc, errors);
        }

        private static void AssertApplies(string xml, string rule, string expectedXml)
        {
            var (doc, errors) = Apply(xml, rule);
            Assert.Empty(errors);
            AssertTree(expectedXml, doc);
        }

        // ================================================================== move

        [Fact]
        public void Move_ElemToElem()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><move><from element='elemC::elemD'/><to element='elemE'/></move></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'/><elemE>D</elemE></elemB></elemA>");
        }

        [Fact]
        public void Move_ElemToAttr()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><move><from element='elemC::elemD'/><to attribute='attrE'/></move></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B' attrE='D'><elemC attrC='C'/></elemB></elemA>");
        }

        [Fact]
        public void Move_AttrToAttr()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><move><from attribute='elemC::attrC'/><to attribute='attrE'/></move></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B' attrE='C'><elemC><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Move_AttrToElem()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><move><from attribute='elemC::attrC'/><to element='elemE'/></move></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC><elemD>D</elemD></elemC><elemE>C</elemE></elemB></elemA>");
        }

        [Fact]
        public void Move_ElemToElem_MultipleLevels()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::elemC::elemD'/><to element='elemE'/></move></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'/></elemB><elemE>D</elemE></elemA>");
        }

        [Fact]
        public void Move_AttrToAttr_MultipleLevels()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from attribute='elemB::elemC::attrC'/><to attribute='attrE'/></move></convert>",
                "<elemA attrA='A' attrE='C'><elemB attrB='B'><elemC><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Move_ElemToAttr_MultipleLevels()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::elemC::elemD'/><to attribute='attrE'/></move></convert>",
                "<elemA attrA='A' attrE='D'><elemB attrB='B'><elemC attrC='C'/></elemB></elemA>");
        }

        [Fact]
        public void Move_AttrToElem_MultipleLevels()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from attribute='elemB::elemC::attrC'/><to element='elemE'/></move></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC><elemD>D</elemD></elemC></elemB><elemE>C</elemE></elemA>");
        }

        [Fact]
        public void Move_DestinationPath_CreatesMissingElements()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::elemC::elemD'/><to element='new1::new2::elemE'/></move></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'/></elemB><new1><new2><elemE>D</elemE></new2></new1></elemA>");
        }

        [Fact]
        public void Move_DestinationPath_ReusesExistingElements()
        {
            // elemB and elemC already exist: elemE lands in elemC, nothing is duplicated.
            AssertApplies(Xml,
                "<convert name='elemA'><move><from attribute='attrA'/><to element='elemB::elemC::elemE'/></move></convert>",
                "<elemA><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD><elemE>A</elemE></elemC></elemB></elemA>");
        }

        [Fact]
        public void Move_AttrToAttrPath_SetsAttributeOnDestinationElement()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from attribute='attrA'/><to attribute='elemB::elemC::attrE'/></move></convert>",
                "<elemA><elemB attrB='B'><elemC attrC='C' attrE='A'><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Move_ToElementAndAttribute_SetsAttributeOnNewElement()
        {
            // The 1.5 -> 1.6 IMU rules use this form: <to element='path' attribute='name'/>.
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::elemC::elemD'/><to element='x::y' attribute='attrE'/></move></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'/></elemB><x><y attrE='D'/></x></elemA>");
        }

        [Fact]
        public void Move_ToElementAndAttribute_FromAttribute()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from attribute='attrA'/><to element='x' attribute='attrE'/></move></convert>",
                "<elemA><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><x attrE='A'/></elemA>");
        }

        [Fact]
        public void Move_ElementWithChildren_IsClonedDeeplyAndRenamed()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB'/><to element='renamed'/></move></convert>",
                "<elemA attrA='A'><renamed attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></renamed></elemA>");
        }

        [Fact]
        public void Move_ToAncestorWithSameName()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::elemC::elemD'/><to element='elemD'/></move></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'/></elemB><elemD>D</elemD></elemA>");
        }

        [Fact]
        public void Move_OverwritesExistingAttribute_WithoutDuplicating()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><move><from element='elemB::elemC::elemD'/><to attribute='attrA'/></move></convert>");
            Assert.Empty(errors);
            Assert.Equal(1, doc.Attributes.Count(a => a.Key == "attrA"));
            Assert.Equal("D", doc.Attr("attrA"));
        }

        [Fact]
        public void Move_ElementWithoutText_ToAttribute_IsNoOpAndKeepsSource()
        {
            // Upstream returns before deleting the source when there is no value to move.
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::elemC'/><to attribute='attrE'/></move></convert>",
                Xml);
        }

        [Fact]
        public void Move_SourceMissing_IsNoOp()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::nothing'/><to element='elemE'/></move>" +
                "<move><from attribute='nothing'/><to attribute='x'/></move>" +
                "<move><from attribute='elemB::nothing'/><to element='y'/></move></convert>",
                Xml);
        }

        [Fact]
        public void Move_SourceParentMissing_DoesNotCreateDestination()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='nope::elemD'/><to element='new1::new2::elemE'/></move></convert>",
                Xml);
        }

        [Fact]
        public void Move_SourceLeafMissing_StillCreatesDestinationPath()
        {
            // Upstream creates the destination path before looking for the source leaf.
            AssertApplies(Xml,
                "<convert name='elemA'><move><from element='elemB::nothing'/><to element='new1::new2::elemE'/></move></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><new1><new2/></new1></elemA>");
        }

        [Theory]
        [InlineData("elemC::")]
        [InlineData("::elemC")]
        [InlineData("::")]
        [InlineData("")]
        public void Move_InvalidSourcePath_QuietlyDoesNothing(string from)
        {
            AssertApplies("<elemA><elemB><elemC><elemD>D</elemD></elemC></elemB></elemA>",
                $"<convert name='elemA'><convert name='elemB'><move><from element='{from}'/><to element='elemE'/></move></convert></convert>",
                "<elemA><elemB><elemC><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Move_InvalidDestinationPath_QuietlyDoesNothing()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><move><from attribute='attrA'/><to element='a::::b'/></move></convert>",
                Xml);
        }

        [Fact]
        public void Move_MissingFromElement_ReportsError()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><move><to element='x'/></move></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("No 'from' element specified", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        [Fact]
        public void Move_MissingToElement_ReportsError()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><copy><from attribute='attrA'/></copy></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("No 'to' element specified", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        [Fact]
        public void Move_ToWithoutElementOrAttribute_ReportsErrorAndKeepsSource()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><move><from attribute='attrA'/><to/></move></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("No 'to' element or attribute specified", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        // ================================================================== copy

        [Fact]
        public void Copy_ElemToElem_KeepsSource()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><copy><from element='elemC::elemD'/><to element='elemE'/></copy></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC><elemE>D</elemE></elemB></elemA>");
        }

        [Fact]
        public void Copy_ElemToAttr_KeepsSource()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><copy><from element='elemB::elemC::elemD'/><to attribute='attrE'/></copy></convert>",
                "<elemA attrA='A' attrE='D'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Copy_AttrToElem_KeepsSource()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><copy><from attribute='elemB::elemC::attrC'/><to element='elemE'/></copy></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><elemE>C</elemE></elemA>");
        }

        [Fact]
        public void Copy_AttrToAttr_KeepsSource()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><copy><from attribute='attrA'/><to attribute='attrE'/></copy></convert>",
                "<elemA attrA='A' attrE='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Copy_ThenMove_SameSource_OneCopyAndOneMove()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><copy><from element='elemB::elemC::elemD'/><to element='first'/></copy>" +
                "<move><from element='elemB::elemC::elemD'/><to element='second'/></move></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'/></elemB><first>D</first><second>D</second></elemA>");
        }

        // ================================================================== add

        [Fact]
        public void Add_ElementAndAttribute()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><add element='elemBB' value='BB'/>" +
                "<convert name='elemC'><convert name='elemD'><add attribute='attrDD' value='DD'/></convert></convert></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD attrDD='DD'>D</elemD></elemC><elemBB>BB</elemBB></elemB></elemA>");
        }

        [Fact]
        public void Add_ElementWithoutValue_AddsEmptyElement()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><add element='empty'/></convert>");
            Assert.Empty(errors);
            var added = doc.At("empty");
            Assert.Null(added.Txt());
            Assert.Empty(added.Children);
        }

        [Fact]
        public void Add_Attribute_OverwritesExistingWithoutDuplicating()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><add attribute='attrA' value='changed'/></convert>");
            Assert.Empty(errors);
            Assert.Equal(1, doc.Attributes.Count(a => a.Key == "attrA"));
            Assert.Equal("changed", doc.Attr("attrA"));
        }

        [Fact]
        public void Add_Element_AppendsEvenWhenOneExists()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><add element='elemB' value='second'/></convert>");
            Assert.Empty(errors);
            Assert.Equal(2, doc.CountChildren("elemB"));
            Assert.Equal("second", doc.At("elemB#1").Txt());
            Assert.Equal("elemB", doc.Children[0].Name);
        }

        [Fact]
        public void Add_EmptyValue_AddsEmptyAttribute()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><add attribute='blank' value=''/></convert>");
            Assert.Empty(errors);
            Assert.Equal("", doc.Attr("blank"));
        }

        [Fact]
        public void Add_WithoutElementOrAttribute_ReportsError()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><convert name='elemB'><add element='elemBB' value='BB'/>" +
                "<convert name='elemC'><convert name='elemD'><add/></convert></convert></convert></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("Exactly one 'element' or 'attribute' must be specified in <add>", error.Message);
            // The valid <add> still ran; elemD is untouched.
            AssertTree("<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC><elemBB>BB</elemBB></elemB></elemA>", doc);
        }

        [Fact]
        public void Add_BothElementAndAttribute_ReportsError()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><add element='e' attribute='a' value='v'/></convert>");
            var error = Assert.Single(errors);
            Assert.Contains("Exactly one 'element' or 'attribute' must be specified in <add>", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        [Fact]
        public void Add_AttributeWithoutValue_ReportsError()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><convert name='elemB'><add element='elemBB' value='BB'/>" +
                "<convert name='elemC'><convert name='elemD'><add attribute='attrDD'/></convert></convert></convert></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("No 'value' specified in <add>", error.Message);
            Assert.Null(doc.At("elemB/elemC/elemD").GetAttribute("attrDD"));
        }

        // ================================================================== remove / remove_empty

        [Fact]
        public void Remove_Element_RemovesEverySibling()
        {
            AssertApplies(RepeatedXml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><remove element='elemD'/></convert></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C' attrEmpty=''/></elemB></elemA>");
        }

        [Fact]
        public void Remove_Element_ViaDescendantName()
        {
            AssertApplies(RepeatedXml,
                "<convert name='elemA'><convert descendant_name='elemC'><remove element='elemD'/></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C' attrEmpty=''/></elemB></elemA>");
        }

        [Fact]
        public void Remove_Element_WithSubElements()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><remove element='elemC'/></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'/></elemA>");
        }

        [Fact]
        public void RemoveEmpty_Element_KeepsElementsWithAttributesOrText()
        {
            var (doc, errors) = Apply(RepeatedXml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><remove_empty element='elemD'/></convert></convert></convert>");
            Assert.Empty(errors);

            var elemC = doc.At("elemB/elemC");
            Assert.Equal(5, elemC.CountChildren("elemD"));

            // the first <elemD/> that is left has an attribute but no value
            var first = elemC.At("elemD");
            Assert.Null(first.Txt());
            Assert.Equal("D", first.Attr("attrD"));

            // the others keep their value
            foreach (var d in elemC.Children.Skip(1))
                Assert.Equal("D", d.Txt());
        }

        [Fact]
        public void RemoveEmpty_Element_ViaDescendantName()
        {
            var (doc, errors) = Apply(RepeatedXml,
                "<convert name='elemA'><convert descendant_name='elemC'><remove_empty element='elemD'/></convert></convert>");
            Assert.Empty(errors);
            Assert.Equal(5, doc.At("elemB/elemC").CountChildren("elemD"));
            Assert.Equal("D", doc.At("elemB/elemC/elemD").Attr("attrD"));
        }

        [Fact]
        public void RemoveEmpty_Element_TreatsWhitespaceOnlyTextAsEmptyButKeepsParents()
        {
            var (doc, errors) = Apply(
                "<root><a>   </a><a><child/></a><a/><a x='1'/><a>t</a></root>",
                "<convert name='root'><remove_empty element='a'/></convert>");
            Assert.Empty(errors);
            AssertTree("<root><a><child/></a><a x='1'/><a>t</a></root>", doc);
        }

        [Fact]
        public void Remove_Descendant_NestedElements()
        {
            AssertApplies(
                @"<sdf><model name='M'><frame name='F1'/><link name='L1'/><link name='L2'/>
                    <model name='NM1'><frame name='L1'/></model>
                    <model name='NM2'><frame name='L2'/></model><link name='L3'/></model></sdf>",
                "<convert name='sdf'><convert descendant_name='model'><remove element='frame'/></convert></convert>",
                @"<sdf><model name='M'><link name='L1'/><link name='L2'/><model name='NM1'/><model name='NM2'/><link name='L3'/></model></sdf>");
        }

        [Fact]
        public void Descendant_IgnoresPluginsAndNamespacedElements()
        {
            var doc = Raw(@"<sdf>
                <elemA><elemB/></elemA>
                <plugin name='P'><elemA><elemB/></elemA></plugin>
                <nsXelemC><elemA><elemB/></elemA></nsXelemC>
            </sdf>");
            // XML parsing drops namespace prefixes, so give the element a namespaced name by hand.
            doc.At("nsXelemC").Name = "nsA:elemC";

            var errors = Converter.Convert(doc,
                Raw("<convert name='sdf'><convert descendant_name='elemA'><remove element='elemB'/></convert></convert>"));
            Assert.Empty(errors);

            // Only the elemB directly under the first elemA is removed.
            Assert.Empty(doc.At("elemA").Children);
            Assert.NotNull(doc.TryAt("plugin/elemA/elemB"));
            Assert.NotNull(doc.TryAt("nsA:elemC/elemA/elemB"));
        }

        [Fact]
        public void Descendant_PluginItselfIsStillMatchedWhenNamed()
        {
            // A <plugin> matching descendant_name is converted; only its descendants are skipped.
            var doc = Raw("<sdf><plugin name='P'><inner a='1'/></plugin></sdf>");
            var errors = Converter.Convert(doc,
                Raw("<convert name='sdf'><convert descendant_name='plugin'><add attribute='seen' value='yes'/></convert></convert>"));
            Assert.Empty(errors);
            Assert.Equal("yes", doc.At("plugin").Attr("seen"));
        }

        [Fact]
        public void Remove_Attribute()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><remove attribute='attrC'/></convert></convert></convert>");
            Assert.Empty(errors);
            Assert.Null(doc.At("elemB/elemC").GetAttribute("attrC"));
            Assert.NotNull(doc.TryAt("elemB/elemC/elemD"));
        }

        [Fact]
        public void RemoveEmpty_Attribute_OnlyRemovesEmptyValues()
        {
            var (doc, errors) = Apply(RepeatedXml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'>" +
                "<remove_empty attribute='attrC'/><remove_empty attribute='attrEmpty'/><remove_empty attribute='absent'/>" +
                "</convert></convert></convert>");
            Assert.Empty(errors);
            var elemC = doc.At("elemB/elemC");
            Assert.Equal("C", elemC.Attr("attrC"));
            Assert.Null(elemC.GetAttribute("attrEmpty"));
        }

        [Fact]
        public void Remove_Attribute_Missing_IsNoOp()
        {
            AssertApplies(Xml, "<convert name='elemA'><remove attribute='nothing'/><remove element='nothing'/></convert>", Xml);
        }

        [Theory]
        [InlineData("<remove/>")]
        [InlineData("<remove_empty/>")]
        [InlineData("<remove element='elemC' attribute='attrC'/>")]
        public void Remove_WithoutExactlyOneTarget_ReportsError(string op)
        {
            var (doc, errors) = Apply(Xml, $"<convert name='elemA'><convert name='elemB'><convert name='elemC'>{op}</convert></convert></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            // upstream words the message for <remove> even when it comes from <remove_empty>
            Assert.Contains("Exactly one 'element' or 'attribute' must be specified in <remove>", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        // ================================================================== map

        [Fact]
        public void Map_ElemToElem_MultipleFromAndToValues()
        {
            var (doc, errors) = Apply(Xml,
                @"<convert name='elemA'><convert name='elemB'><convert name='elemC'>
                    <map><from name='elemD'><value>D</value></from><to name='elemE'><value>E</value></to></map>
                    <map><from name='elemD'><value>d</value><value>D</value></from><to name='elemF'><value>f</value><value>F</value></to></map>
                    <map><from name='elemD'><value>d</value><value>D</value></from><to name='elemG'><value>g</value></to></map>
                    <map><from name='elemD'><value>e</value><value>E</value></from><to name='elemH'><value>h</value><value>H</value></to></map>
                  </convert></convert></convert>");
            Assert.Empty(errors);

            var elemC = doc.At("elemB/elemC");
            Assert.Equal("D", elemC.At("elemD").Txt());
            Assert.Equal("E", elemC.At("elemE").Txt());
            Assert.Equal("F", elemC.At("elemF").Txt());
            Assert.Equal("g", elemC.At("elemG").Txt()); // fewer 'to' values: the last one is reused
            Assert.Null(elemC.TryAt("elemH"));          // no match: nothing created
        }

        [Fact]
        public void Map_ElemToAttr()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><map><from name='elemC/elemD'><value>D</value></from><to name='@attrE'><value>E</value></to></map></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B' attrE='E'><elemC attrC='C'><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Map_AttrToAttr()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><map><from name='@attrB'><value>B</value></from><to name='@attrE'><value>E</value></to></map></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B' attrE='E'><elemC attrC='C'><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Map_AttrToElem()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><map><from name='@attrB'><value>B</value></from><to name='elemE'><value>E</value></to></map></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC><elemE>E</elemE></elemB></elemA>");
        }

        [Fact]
        public void Map_ElemToElem_MultipleLevels_CreatesDestinationPath()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><map><from name='elemB/elemC/elemD'><value>D</value></from><to name='elemCC/elemDD/elemE'><value>E</value></to></map></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><elemCC><elemDD><elemE>E</elemE></elemDD></elemCC></elemA>");
        }

        [Fact]
        public void Map_AttrToAttr_MultipleLevels_CreatesDestinationPath()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><map><from name='elemB/elemC/@attrC'><value>C</value></from><to name='elemCC/elemDD/@attrDD'><value>DD</value></to></map></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><elemCC><elemDD attrDD='DD'/></elemCC></elemA>");
        }

        [Fact]
        public void Map_ElemToAttr_MultipleLevels()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><map><from name='elemB/elemC/elemD'><value>D</value></from><to name='elemCC/elemDD/@attrDD'><value>DD</value></to></map></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><elemCC><elemDD attrDD='DD'/></elemCC></elemA>");
        }

        [Fact]
        public void Map_AttrToElem_MultipleLevels()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><map><from name='elemB/elemC/@attrC'><value>C</value></from><to name='elemCC/elemDD/elemE'><value>E</value></to></map></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><elemCC><elemDD><elemE>E</elemE></elemDD></elemCC></elemA>");
        }

        [Fact]
        public void Map_ToExistingPath_ReusesElements()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><map><from name='@attrA'><value>A</value></from><to name='elemB/elemC/@attrZ'><value>Z</value></to></map></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C' attrZ='Z'><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Map_ToExistingAttribute_IsOverwrittenWithoutDuplicating()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><map><from name='@attrA'><value>A</value></from><to name='@attrA'><value>changed</value></to></map></convert>");
            Assert.Empty(errors);
            Assert.Equal(1, doc.Attributes.Count(a => a.Key == "attrA"));
            Assert.Equal("changed", doc.Attr("attrA"));
        }

        [Fact]
        public void Map_ToExistingElement_ReplacesItsValue()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><map><from name='elemD'><value>D</value></from><to name='elemD'><value>changed</value></to></map></convert></convert></convert>");
            Assert.Empty(errors);
            var elemC = doc.At("elemB/elemC");
            Assert.Equal(1, elemC.CountChildren("elemD"));
            Assert.Equal("changed", elemC.At("elemD").Txt());
        }

        [Fact]
        public void Map_ToExistingEmptyElement_GetsTheValue()
        {
            var (doc, errors) = Apply("<r><src>a</src><dst/></r>",
                "<convert name='r'><map><from name='src'><value>a</value></from><to name='dst'><value>b</value></to></map></convert>");
            Assert.Empty(errors);
            Assert.Equal(1, doc.CountChildren("dst"));
            Assert.Equal("b", doc.At("dst").Txt());
        }

        [Fact]
        public void Map_DuplicateFromValues_LastEntryWins()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><map><from name='@attrA'><value>A</value><value>A</value></from><to name='@out'><value>first</value><value>second</value></to></map></convert>");
            Assert.Empty(errors);
            Assert.Equal("second", doc.Attr("out"));
        }

        [Fact]
        public void Map_NoMatch_LeavesTheTreeUntouched()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><map><from name='@attrA'><value>x</value><value>y</value></from><to name='@out'><value>1</value></to></map></convert>",
                Xml);
        }

        [Fact]
        public void Map_SourceMissing_IsSilent()
        {
            AssertApplies(Xml,
                @"<convert name='elemA'>
                    <map><from name='@nothing'><value>A</value></from><to name='@out'><value>1</value></to></map>
                    <map><from name='nothing'><value>A</value></from><to name='@out'><value>1</value></to></map>
                    <map><from name='nothing/deeper/@x'><value>A</value></from><to name='@out'><value>1</value></to></map>
                    <map><from name='elemB/elemC'><value>A</value></from><to name='@out'><value>1</value></to></map>
                  </convert>",
                Xml);
        }

        [Fact]
        public void Map_ValuesAreComparedExactly()
        {
            // case and surrounding text matter for attribute values; element text is trimmed by the parser
            var (doc, errors) = Apply("<r a=' x ' b='X'><c>  x  </c></r>",
                @"<convert name='r'>
                    <map><from name='@a'><value>x</value></from><to name='@out1'><value>1</value></to></map>
                    <map><from name='@b'><value>x</value></from><to name='@out2'><value>2</value></to></map>
                    <map><from name='c'><value>x</value></from><to name='@out3'><value>3</value></to></map>
                  </convert>");
            Assert.Empty(errors);
            Assert.Null(doc.GetAttribute("out1"));
            Assert.Null(doc.GetAttribute("out2"));
            Assert.Equal("3", doc.Attr("out3"));
        }

        [Fact]
        public void Map_InvalidDefinitions_ReportTheUpstreamErrors_AndLeaveTheTreeAlone()
        {
            const string rule = @"<convert name='elemA'>
                <map/>
                <map><from/></map>
                <map><from/><to/></map>
                <map><from name=''/><to/></map>
                <map><from name='attrA'/><to name=''/></map>
                <map><from name='attrA'/><to name='attrB'/></map>
                <map><from name='attrA'><value/></from><to name='attrB'/></map>
                <map><from name='attrA'><value/></from><to name='attrB'><value/></to></map>
                <map><from name='attrA'><value>A</value></from><to name='attrB'><value/></to></map>
                <map><from name='attrA'><value>A</value><value/></from><to name='attrB'><value>A1</value></to></map>
                <map><from name='attrA'><value>A</value><value>B</value></from><to name='attrB'><value>A1</value><value/></to></map>
                <convert name='elemB'>
                  <map><from name='elemC/'><value>C</value></from><to name='elemE'><value>E</value></to></map>
                  <map><from name='elemC/@'><value>C</value></from><to name='elemE'><value>E</value></to></map>
                  <map><from name='/elemC'><value>C</value></from><to name='elemE'><value>E</value></to></map>
                  <map><from name='elemC/elemD'><value>D</value></from><to name='elemE/'><value>E</value></to></map>
                  <map><from name='elemC/elemD'><value>D</value></from><to name='elemE/@'><value>E</value></to></map>
                  <map><from name='elemC/elemD'><value>D</value></from><to name='/elemE'><value>E</value></to></map>
                </convert>
              </convert>";

            var (doc, errors) = Apply(Xml, rule);

            // <convert> blocks run before the operations of the enclosing element, hence the order.
            string[] expected =
            {
                "<from> has invalid name attribute",                       // elemC/
                "<from> has invalid name attribute",                       // elemC/@
                "<to> has invalid name attribute",                         // elemE/
                "<to> has invalid name attribute",                         // elemE/@
                "<to> has invalid name attribute",                         // /elemE
                "<map> element requires a <from> child element.",
                "<map> element requires a <to> child element.",
                "<from> element requires a non-empty name attribute.",
                "<from> element requires a non-empty name attribute.",
                "<to> element requires a non-empty name attribute.",
                "<from> element requires at least one <value> element",
                "<to> element requires at least one <value> element",
                "from value must not be empty.",
                "to value must not be empty.",
                "from value must not be empty.",
                "to value must not be empty.",
            };
            Assert.Equal(expected.Length, errors.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(ErrorCode.ConversionError, errors[i].Code);
                Assert.Contains(expected[i], errors[i].Message);
            }

            // Only invalid statements: the tree is exactly as before.
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        [Fact]
        public void Map_InvalidDestination_CreatesNothing()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><map><from name='@attrA'><value>A</value></from><to name='a//b/c'><value>1</value></to></map></convert>");
            Assert.Single(errors);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        // ================================================================== rename

        [Fact]
        public void Rename_ElemToElem()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><rename><from element='elemD'/><to element='elemE'/></rename></convert></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC attrC='C'><elemE>D</elemE></elemC></elemB></elemA>");
        }

        [Fact]
        public void Rename_ElemToElem_KeepsThePositionAmongSiblings()
        {
            AssertApplies("<r><a>1</a><b>2</b><c>3</c></r>",
                "<convert name='r'><rename><from element='b'/><to element='z'/></rename></convert>",
                "<r><a>1</a><z>2</z><c>3</c></r>");
        }

        [Fact]
        public void Rename_OnlyTheFirstMatchingElement()
        {
            AssertApplies("<r><b>1</b><b>2</b></r>",
                "<convert name='r'><rename><from element='b'/><to element='z'/></rename></convert>",
                "<r><z>1</z><b>2</b></r>");
        }

        [Fact]
        public void Rename_AttrToElemWithAttr()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><rename><from attribute='attrC'/><to element='elemE' attribute='attrE'/></rename></convert></convert></convert>",
                "<elemA attrA='A'><elemB attrB='B'><elemC><elemD>D</elemD><elemE attrE='C'/></elemC></elemB></elemA>");
        }

        [Fact]
        public void Rename_AttrToElemWithText_AppendsTheElement()
        {
            AssertApplies("<r static='true'><a/></r>",
                "<convert name='r'><rename><from attribute='static'/><to element='static'/></rename></convert>",
                "<r><a/><static>true</static></r>");
        }

        [Fact]
        public void Rename_ElemAttributeToElement()
        {
            AssertApplies("<r><a b='v'/></r>",
                "<convert name='r'><rename><from element='a' attribute='b'/><to element='c'/></rename></convert>",
                "<r><c>v</c></r>");
        }

        [Fact]
        public void Rename_ElemToAttributeOfNewElement()
        {
            AssertApplies("<r><a>v</a><k/></r>",
                "<convert name='r'><rename><from element='a'/><to element='c' attribute='d'/></rename></convert>",
                "<r><c d='v'/><k/></r>");
        }

        [Fact]
        public void Rename_AttributeValueIsCopiedVerbatim()
        {
            var (doc, errors) = Apply("<r s='  keep  me  '/>",
                "<convert name='r'><rename><from attribute='s'/><to element='e'/></rename></convert>");
            Assert.Empty(errors);
            Assert.Equal("  keep  me  ", doc.At("e").Txt());
            Assert.Null(doc.GetAttribute("s"));
        }

        [Fact]
        public void Rename_SourceWithoutValue_IsSilentNoOp()
        {
            // an element without text and an absent attribute have no value to carry over
            AssertApplies("<r><a/></r>",
                "<convert name='r'><rename><from element='a'/><to element='b'/></rename><rename><from attribute='x'/><to element='y'/></rename></convert>",
                "<r><a/></r>");
        }

        [Fact]
        public void Rename_NoFromTarget_IsSilentNoOp()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><rename><from/><to element='elemE' attribute='attrE'/></rename></convert></convert></convert>",
                Xml);
        }

        [Fact]
        public void Rename_NoToElementName_ReportsError()
        {
            var (doc, errors) = Apply(Xml,
                "<convert name='elemA'><convert name='elemB'><convert name='elemC'><rename><from attribute='attrC'/><to attribute='attrE'/></rename></convert></convert></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("No 'to' element name specified", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        [Fact]
        public void Rename_MissingToElement_ReportsError()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><rename><from attribute='attrA'/></rename></convert>");
            var error = Assert.Single(errors);
            Assert.Contains("No 'to' element name specified", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        [Fact]
        public void Rename_MissingSourceWithBadTarget_IsSilent()
        {
            // the source is checked first, so an unusable <to> is only reported when there is something to rename
            AssertApplies(Xml, "<convert name='elemA'><rename><from attribute='nothing'/><to attribute='x'/></rename></convert>", Xml);
        }

        [Fact]
        public void Rename_MissingFromElement_ReportsError()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><rename><to element='x'/></rename></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("No 'from' element name specified", error.Message);
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        // ================================================================== engine

        [Fact]
        public void NestedConvertBlocks_RunBeforeTheOperationsOfTheirParent()
        {
            // The nested block adds attribute x to elemB; the parent's copy runs afterwards and sees it.
            AssertApplies(Xml,
                "<convert name='elemA'><copy><from attribute='elemB::x'/><to attribute='seen'/></copy>" +
                "<convert name='elemB'><add attribute='x' value='1'/></convert></convert>",
                "<elemA attrA='A' seen='1'><elemB attrB='B' x='1'><elemC attrC='C'><elemD>D</elemD></elemC></elemB></elemA>");
        }

        [Fact]
        public void Operations_RunInDocumentOrder()
        {
            AssertApplies(Xml,
                "<convert name='elemA'><add attribute='n' value='1'/><add attribute='n' value='2'/>" +
                "<move><from attribute='n'/><to element='n'/></move><add attribute='n' value='3'/></convert>",
                "<elemA attrA='A' n='3'><elemB attrB='B'><elemC attrC='C'><elemD>D</elemD></elemC></elemB><n>2</n></elemA>");
        }

        [Fact]
        public void NamedConvert_AppliesToEverySiblingWithThatName()
        {
            var (doc, errors) = Apply("<r><item/><other/><item/><item/></r>",
                "<convert name='r'><convert name='item'><add attribute='seen' value='yes'/></convert></convert>");
            Assert.Empty(errors);
            Assert.Equal(new[] { "yes", null, "yes", "yes" }, doc.Children.Select(c => c.Attr("seen")).ToArray());
        }

        [Fact]
        public void NamedConvert_DoesNotLookDeeperThanDirectChildren()
        {
            var (doc, errors) = Apply("<r><wrap><item/></wrap></r>",
                "<convert name='r'><convert name='item'><add attribute='seen' value='yes'/></convert></convert>");
            Assert.Empty(errors);
            Assert.Null(doc.At("wrap/item").GetAttribute("seen"));
        }

        [Fact]
        public void DescendantConvert_IsAppliedAtEveryDepthAndToTheMatchesChildren()
        {
            var (doc, errors) = Apply("<r><item><item><item/></item></item><x><item/></x></r>",
                "<convert name='r'><convert descendant_name='item'><add attribute='seen' value='yes'/></convert></convert>");
            Assert.Empty(errors);
            Assert.Equal(4, doc.Descendants().Count(e => e.Name == "item" && e.Attr("seen") == "yes"));
            Assert.Equal(4, doc.Descendants().Count(e => e.Name == "item"));
        }

        [Fact]
        public void DescendantConvert_WithNestedNamedConvert()
        {
            var (doc, errors) = Apply(
                "<r><a><item><sub/></item></a><item><sub/></item></r>",
                "<convert name='r'><convert descendant_name='item'><convert name='sub'><add attribute='hit' value='1'/></convert></convert></convert>");
            Assert.Empty(errors);
            Assert.Equal("1", doc.At("a/item/sub").Attr("hit"));
            Assert.Equal("1", doc.At("item/sub").Attr("hit"));
        }

        [Fact]
        public void DescendantBlocks_RunInOrder_ALaterBlockSeesWhatAnEarlierOneAdded()
        {
            var (doc, errors) = Apply("<r><item/><x><item/></x></r>",
                "<convert name='r'><convert descendant_name='item'><add element='sub'/></convert>" +
                "<convert descendant_name='sub'><add attribute='hit' value='1'/></convert></convert>");
            Assert.Empty(errors);
            Assert.Equal("1", doc.At("item/sub").Attr("hit"));
            Assert.Equal("1", doc.At("x/item/sub").Attr("hit"));
        }

        [Fact]
        public void DescendantBlocks_AnEarlierBlockDoesNotSeeLaterAdditions()
        {
            var (doc, errors) = Apply("<r><item/></r>",
                "<convert name='r'><convert descendant_name='sub'><add attribute='hit' value='1'/></convert>" +
                "<convert descendant_name='item'><add element='sub'/></convert></convert>");
            Assert.Empty(errors);
            // 'sub' block ran first, when no sub existed yet
            Assert.Null(doc.At("item/sub").GetAttribute("hit"));
        }

        [Fact]
        public void UnknownOperation_ReportsError()
        {
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><frobnicate/><add attribute='ok' value='1'/></convert>");
            var error = Assert.Single(errors);
            Assert.Equal(ErrorCode.ConversionError, error.Code);
            Assert.Contains("Unknown convert element[frobnicate]", error.Message);
            Assert.Equal("1", doc.Attr("ok")); // the other operations still run
        }

        [Fact]
        public void EmptyConvertDocument_ChangesNothing()
        {
            AssertApplies(Xml, "<convert name='elemA'/>", Xml);
        }

        [Fact]
        public void ConvertBlock_ForMissingElement_IsSkipped()
        {
            AssertApplies(Xml, "<convert name='elemA'><convert name='nothing'><add attribute='x' value='1'/></convert></convert>", Xml);
        }

        // ================================================================== deprecated

        [Fact]
        public void Deprecated_UnderErrPolicy_ReportsTheWalkedPath()
        {
            var config = new ParserConfig { WarningsPolicy = EnforcementPolicy.Err };
            var (doc, errors) = Apply(Xml, "<convert name='elemA'><deprecated>elemB/elemC/attrC</deprecated></convert>", config);

            var warning = Assert.Single(errors, e => e.Code == ErrorCode.Warning);
            Assert.Equal("Deprecated SDF Values in original file: \n<elemB>\n  <elemC attrC='C'\n", warning.Message);

            // like upstream, <deprecated> is not an operation, so it is also reported as unknown
            Assert.Single(errors, e => e.Code == ErrorCode.ConversionError && e.Message.Contains("Unknown convert element[deprecated]"));
            Assert.Equal(Dump(Raw(Xml)), Dump(doc));
        }

        [Fact]
        public void Deprecated_TopLevelAttribute()
        {
            var config = new ParserConfig { WarningsPolicy = EnforcementPolicy.Err };
            var (_, errors) = Apply(Xml, "<convert name='elemA'><deprecated>attrA</deprecated></convert>", config);
            var warning = Assert.Single(errors, e => e.Code == ErrorCode.Warning);
            Assert.Equal("Deprecated SDF Values in original file: \n attrA='A'\n", warning.Message);
        }

        [Fact]
        public void Deprecated_PathNotPresent_StillWarnsLikeUpstream()
        {
            var config = new ParserConfig { WarningsPolicy = EnforcementPolicy.Err };
            var (_, errors) = Apply(Xml, "<convert name='elemA'><deprecated>nothing/here</deprecated></convert>", config);
            var warning = Assert.Single(errors, e => e.Code == ErrorCode.Warning);
            Assert.Equal("Deprecated SDF Values in original file: \n\n", warning.Message);
        }

        [Fact]
        public void Deprecated_MultipleEntriesAreAllReported_InNestedBlocksToo()
        {
            var config = new ParserConfig { WarningsPolicy = EnforcementPolicy.Err };
            var (_, errors) = Apply(Xml,
                "<convert name='elemA'><deprecated>attrA</deprecated><deprecated>elemB</deprecated>" +
                "<convert name='elemB'><deprecated>attrB</deprecated></convert></convert>", config);
            Assert.Equal(3, errors.Count(e => e.Code == ErrorCode.Warning));
        }

        [Theory]
        [InlineData(EnforcementPolicy.Warn)]
        [InlineData(EnforcementPolicy.Log)]
        public void Deprecated_UnderWarnOrLogPolicy_IsNotAnError(EnforcementPolicy policy)
        {
            var config = new ParserConfig { WarningsPolicy = policy };
            var (_, errors) = Apply(Xml, "<convert name='elemA'><deprecated>attrA</deprecated></convert>", config);
            Assert.DoesNotContain(errors, e => e.Code == ErrorCode.Warning);
        }

        [Fact]
        public void Deprecated_WithoutConfig_IsNotAnError()
        {
            var (_, errors) = Apply(Xml, "<convert name='elemA'><deprecated>attrA</deprecated></convert>");
            Assert.DoesNotContain(errors, e => e.Code == ErrorCode.Warning);
        }

        [Fact]
        public void Deprecated_WithoutText_DoesNotThrow()
        {
            var config = new ParserConfig { WarningsPolicy = EnforcementPolicy.Err };
            var (_, errors) = Apply(Xml, "<convert name='elemA'><deprecated/></convert>", config);
            Assert.Single(errors, e => e.Code == ErrorCode.Warning);
        }

        // ================================================================== API

        [Fact]
        public void NullArguments_Throw()
        {
            var doc = Raw(Xml);
            var rule = Raw("<convert name='elemA'/>");
            Assert.Throws<ArgumentNullException>(() => Converter.Convert(null!, rule));
            Assert.Throws<ArgumentNullException>(() => Converter.Convert(doc, (Element)null!));
            Assert.Throws<ArgumentNullException>(() => Converter.Convert(null!, "1.6"));
            Assert.Throws<ArgumentNullException>(() => Converter.Convert(doc, (string)null!));
            Assert.Throws<ArgumentNullException>(() => Converter.ConvertToLatest(null!));
        }
    }
}
